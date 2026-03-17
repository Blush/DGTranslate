using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TextCopy;

namespace DGTranslate.Services;

public class WinClipboardService : IClipboardService
{
    private const int MaxRetries = 10;
    private const int RetryDelayMs = 20;
    private const int RestoreMaxRetries = 10;
    private const int RestoreRetryDelayMs = 20;

    private readonly IClipboard _clipboard = new Clipboard();
    private readonly ILogger<WinClipboardService> _logger;
    private static readonly StaDispatcher Dispatcher = new();

    private static readonly uint HtmlFormat = RegisterClipboardFormat("HTML Format");
    private static readonly ConcurrentDictionary<string, uint> OwnedClipboardSequenceByToken = new(StringComparer.Ordinal);

    public WinClipboardService(ILogger<WinClipboardService>? logger = null)
    {
        _logger = logger ?? NullLogger<WinClipboardService>.Instance;
    }

    public Task<(bool ok, string? text)> ReadTextAsync()
    {
        return RetryClipboardAsync(async () =>
        {
            var text = await _clipboard.GetTextAsync();
            return (true, text);
        }, (false, null));
    }

    public Task<object?> CaptureSnapshotAsync()
    {
        return RunInStaAsync<object?>(() =>
        {
            try
            {
                return RetryClipboard(() =>
                {
                    int hr = OleGetClipboard(out var sourceDataObject);
                    if (hr < 0)
                    {
                        Marshal.ThrowExceptionForHR(hr);
                    }

                    if (sourceDataObject is null)
                    {
                        return null;
                    }

                    var copied = DeepCopiedDataObject.CreateFrom(sourceDataObject, (message, ex) =>
                    {
                        if (ex is null)
                        {
                            _logger.LogWarning("{Message}", message);
                        }
                        else
                        {
                            _logger.LogWarning(ex, "{Message}", message);
                        }
                    });
                    var snapshot = new ClipboardSnapshot(copied);

                    return snapshot;
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "CaptureSnapshotAsync failed.");
                return null;
            }
        });
    }

    public Task<bool> WriteTextAsync(string text)
    {
        return RetryClipboardAsync(async () =>
        {
            await _clipboard.SetTextAsync(text);
            return true;
        }, false);
    }

    public Task<string?> WriteTemporaryTextAsync(string text)
    {
        return RetryClipboardAsync(async () =>
        {
            await _clipboard.SetTextAsync(text);
            string token = Guid.NewGuid().ToString("N");
            OwnedClipboardSequenceByToken[token] = GetClipboardSequenceNumber();
            return token;
        }, (string?)null);
    }

    public Task RestoreAsync(object? snapshot)
    {
        return RunInStaAsync(() =>
        {
            try
            {
                if (snapshot is ClipboardSnapshot clipboardSnapshot)
                {
                    RetryClipboard(
                        () => RestoreSnapshotInternal(clipboardSnapshot),
                        RestoreMaxRetries,
                        RestoreRetryDelayMs);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RestoreAsync failed.");
            }
            finally
            {
                if (snapshot is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
        });
    }

    public Task RestoreSnapshotIfOwnedAsync(object? snapshot, string ownershipToken)
    {
        return RunInStaAsync(() =>
        {
            try
            {
                if (snapshot is not ClipboardSnapshot clipboardSnapshot)
                {
                    return;
                }

                if (!OwnedClipboardSequenceByToken.TryGetValue(ownershipToken, out var ownedSequence))
                {
                    return;
                }

                uint currentSequence = GetClipboardSequenceNumber();
                if (currentSequence != ownedSequence)
                {
                    return;
                }

                RetryClipboard(
                    () => RestoreSnapshotInternal(clipboardSnapshot),
                    RestoreMaxRetries,
                    RestoreRetryDelayMs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RestoreSnapshotIfOwnedAsync failed.");
            }
            finally
            {
                OwnedClipboardSequenceByToken.TryRemove(ownershipToken, out _);
                if (snapshot is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
        });
    }

    public bool IsHtmlFormatAvailable()
    {
        return RunInStaAsync(() => IsClipboardFormatAvailable(HtmlFormat)).GetAwaiter().GetResult();
    }

    public Task<string?> GetHtmlTextAsync()
    {
        return RunInStaAsync(() =>
        {
            try
            {
                return RetryClipboard(ReadClipboardHtmlTextInternal);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetHtmlTextAsync failed.");
                return null;
            }
        });
    }

    private static bool RestoreSnapshotInternal(ClipboardSnapshot snapshot)
    {
        int setHr = OleSetClipboard(snapshot.DataObject);
        if (setHr < 0)
        {
            Marshal.ThrowExceptionForHR(setHr);
        }

        int flushHr = OleFlushClipboard();
        if (flushHr < 0)
        {
            Marshal.ThrowExceptionForHR(flushHr);
        }

        return true;
    }

    private static string? ReadClipboardHtmlTextInternal()
    {
        if (!OpenClipboard(IntPtr.Zero))
        {
            return null;
        }

        try
        {
            IntPtr hGlobal = GetClipboardData(HtmlFormat);
            if (hGlobal == IntPtr.Zero)
            {
                return null;
            }

            IntPtr pData = GlobalLock(hGlobal);
            if (pData == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                int size = (int)GlobalSize(hGlobal);
                byte[] data = new byte[size];
                Marshal.Copy(pData, data, 0, size);

                int length = Array.IndexOf(data, (byte)0);
                if (length == -1)
                {
                    length = size;
                }

                return Encoding.UTF8.GetString(data, 0, length);
            }
            finally
            {
                GlobalUnlock(hGlobal);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    private static T RetryClipboard<T>(Func<T> operation, int maxRetries = MaxRetries, int retryDelayMs = RetryDelayMs)
    {
        Exception? lastException = null;

        for (int i = 0; i < maxRetries; i++)
        {
            try
            {
                return operation();
            }
            catch (Exception ex)
            {
                lastException = ex;
            }

            Thread.Sleep(retryDelayMs);
        }

        if (lastException is not null)
        {
            throw lastException;
        }

        throw new InvalidOperationException("Clipboard operation failed.");
    }

    private async Task<T> RetryClipboardAsync<T>(Func<Task<T>> operation, T fallback, int maxRetries = MaxRetries, int retryDelayMs = RetryDelayMs)
    {
        Exception? lastException = null;

        for (int i = 0; i < maxRetries; i++)
        {
            try
            {
                return await operation();
            }
            catch (Exception ex)
            {
                lastException = ex;
            }

            await Task.Delay(retryDelayMs);
        }

        if (lastException is not null)
        {
            _logger.LogWarning(lastException, "Clipboard async operation failed after retries; returning fallback.");
        }

        return fallback;
    }

    private static Task<T> RunInStaAsync<T>(Func<T> action)
    {
        return Dispatcher.Run(action);
    }

    private static Task RunInStaAsync(Action action)
    {
        return RunInStaAsync(() =>
        {
            action();
            return true;
        });
    }

    private sealed class StaDispatcher
    {
        private readonly BlockingCollection<Action> _queue = new();
        private readonly Thread _thread;
        private int _threadId;

        public StaDispatcher()
        {
            _thread = new Thread(ThreadMain)
            {
                IsBackground = true
            };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
        }

        public Task<T> Run<T>(Func<T> action)
        {
            if (Thread.CurrentThread.ManagedThreadId == _threadId)
            {
                try
                {
                    return Task.FromResult(action());
                }
                catch (Exception ex)
                {
                    return Task.FromException<T>(ex);
                }
            }

            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            _queue.Add(() =>
            {
                try
                {
                    tcs.SetResult(action());
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            });

            return tcs.Task;
        }

        private void ThreadMain()
        {
            _threadId = Thread.CurrentThread.ManagedThreadId;

            int hr = OleInitialize(IntPtr.Zero);
            if (hr < 0)
            {
                throw new COMException("OleInitialize failed.", hr);
            }

            try
            {
                foreach (var work in _queue.GetConsumingEnumerable())
                {
                    work();
                }
            }
            finally
            {
                OleUninitialize();
            }
        }
    }

    private sealed class ClipboardSnapshot : IDisposable
    {
        public ClipboardSnapshot(DeepCopiedDataObject dataObject)
        {
            DataObject = dataObject;
        }

        public DeepCopiedDataObject DataObject { get; }

        public void Dispose()
        {
            DataObject.Dispose();
        }
    }

    private sealed class DeepCopiedDataObject : IDataObject, IDisposable
    {
        private const int SOk = 0;
        private const int ENotImpl = unchecked((int)0x80004001);
        private const int OLEEAdvisenotSupported = unchecked((int)0x80040003);
        private const int DVEFormatEtc = unchecked((int)0x80040064);
        private const int DVETymed = unchecked((int)0x80040068);

        private readonly List<Entry> _entries = new();

        public static DeepCopiedDataObject CreateFrom(IDataObject source, Action<string, Exception?>? logWarning = null)
        {
            var result = new DeepCopiedDataObject();

            IEnumFORMATETC enumFormatEtc = source.EnumFormatEtc(DATADIR.DATADIR_GET);
            FORMATETC[] buffer = new FORMATETC[1];
            int[] fetched = new int[1];
            var seen = new HashSet<string>(StringComparer.Ordinal);

            while (enumFormatEtc.Next(1, buffer, fetched) == SOk && fetched[0] == 1)
            {
                FORMATETC original = buffer[0];
                foreach (var candidateTymed in ExpandTymed(original.tymed))
                {
                    FORMATETC request = original;
                    request.tymed = candidateTymed;

                    string key = $"{request.cfFormat}|{(int)request.tymed}|{request.dwAspect}|{request.lindex}";
                    if (!seen.Add(key))
                    {
                        continue;
                    }

                    try
                    {
                        source.GetData(ref request, out STGMEDIUM medium);
                        try
                        {
                            if (result.TryAdd(request, medium))
                            {
                            }
                        }
                        finally
                        {
                            ReleaseStgMedium(ref medium);
                        }
                    }
                    catch (COMException ex)
                    {
                        // DV_E_FORMATETC / DV_E_TYMED are expected while probing alternative TYMED values.
                        if (ex.ErrorCode != DVEFormatEtc && ex.ErrorCode != DVETymed)
                        {
                            logWarning?.Invoke(
                                $"DeepCopiedDataObject.CreateFrom: GetData failed for cfFormat={request.cfFormat}, tymed={request.tymed}, aspect={request.dwAspect}, lindex={request.lindex}, hresult=0x{ex.ErrorCode:X8}.",
                                ex);
                        }
                    }
                }
            }

            return result;
        }

        public void Dispose()
        {
            foreach (var entry in _entries)
            {
                entry.Dispose();
            }
        }

        private bool TryAdd(FORMATETC fmt, STGMEDIUM medium)
        {
            switch (medium.tymed)
            {
                case TYMED.TYMED_HGLOBAL:
                {
                    byte[] bytes = CopyHGlobalToBytes(medium.unionmember);
                    _entries.Add(Entry.CreateHGlobal(fmt, bytes));
                    return true;
                }
                case TYMED.TYMED_ISTREAM:
                {
                    byte[] bytes = ReadIStreamToBytes(medium.unionmember);
                    _entries.Add(Entry.CreateIStream(fmt, bytes));
                    return true;
                }
                case TYMED.TYMED_FILE:
                {
                    string file = Marshal.PtrToStringUni(medium.unionmember) ?? string.Empty;
                    _entries.Add(Entry.CreateFile(fmt, file));
                    return true;
                }
                case TYMED.TYMED_GDI:
                case TYMED.TYMED_ENHMF:
                case TYMED.TYMED_MFPICT:
                {
                    IntPtr duplicated = OleDuplicateData(medium.unionmember, (uint)fmt.cfFormat, 0);
                    if (duplicated == IntPtr.Zero)
                    {
                        return false;
                    }

                    _entries.Add(Entry.CreateHandle(fmt, duplicated, medium.tymed));
                    return true;
                }
                default:
                    return false;
            }
        }

        public void GetData(ref FORMATETC formatetc, out STGMEDIUM medium)
        {
            var entry = FindEntry(formatetc);
            if (entry is null)
            {
                entry = FindEntryIgnoringTymed(formatetc);
                if (entry is null)
                {
                    throw new COMException("Unsupported format.", DVEFormatEtc);
                }
            }

            if (TryPickRequestedTymed(formatetc.tymed, entry, out var requestedTymed))
            {
                medium = entry.CreateMedium(requestedTymed);
                return;
            }

            medium = entry.CreateMedium();
        }

        public void GetDataHere(ref FORMATETC formatetc, ref STGMEDIUM medium)
        {
            throw new COMException("GetDataHere is not implemented.", ENotImpl);
        }

        public int QueryGetData(ref FORMATETC formatetc)
        {
            var entry = FindEntry(formatetc);
            if (entry is not null)
            {
                return SOk;
            }

            entry = FindEntryIgnoringTymed(formatetc);
            if (entry is null)
            {
                return DVEFormatEtc;
            }

            return formatetc.tymed == 0 || TryPickRequestedTymed(formatetc.tymed, entry, out _)
                ? SOk
                : DVETymed;
        }

        public int GetCanonicalFormatEtc(ref FORMATETC formatetcIn, out FORMATETC formatetcOut)
        {
            formatetcOut = formatetcIn;
            formatetcOut.ptd = IntPtr.Zero;
            return ENotImpl;
        }

        public void SetData(ref FORMATETC formatetc, ref STGMEDIUM medium, bool release)
        {
            throw new COMException("SetData is not supported.", ENotImpl);
        }

        public IEnumFORMATETC EnumFormatEtc(DATADIR direction)
        {
            if (direction != DATADIR.DATADIR_GET)
            {
                throw new COMException("Only DATADIR_GET is supported.", ENotImpl);
            }

            var formats = new List<FORMATETC>(_entries.Count);
            for (int i = 0; i < _entries.Count; i++)
            {
                formats.Add(_entries[i].Format);
            }

            return new FormatEtcEnumerator(formats.ToArray());
        }

        public int DAdvise(ref FORMATETC pFormatetc, ADVF advf, IAdviseSink adviseSink, out int connection)
        {
            connection = 0;
            return OLEEAdvisenotSupported;
        }

        public void DUnadvise(int connection)
        {
        }

        public int EnumDAdvise(out IEnumSTATDATA enumAdvise)
        {
            enumAdvise = null!;
            return OLEEAdvisenotSupported;
        }

        private Entry? FindEntry(FORMATETC request)
        {
            foreach (var entry in _entries)
            {
                if (!IsMetaMatch(entry.Format, request))
                {
                    continue;
                }

                if (request.tymed != 0 && (request.tymed & entry.Format.tymed) == 0)
                {
                    continue;
                }

                return entry;
            }

            return null;
        }

        private Entry? FindEntryIgnoringTymed(FORMATETC request)
        {
            foreach (var entry in _entries)
            {
                if (IsMetaMatch(entry.Format, request))
                {
                    return entry;
                }
            }

            return null;
        }

        private static bool IsMetaMatch(FORMATETC stored, FORMATETC request)
        {
            if (stored.cfFormat != request.cfFormat)
            {
                return false;
            }

            if (request.dwAspect != 0 && stored.dwAspect != request.dwAspect)
            {
                return false;
            }

            if (request.lindex != -1 && stored.lindex != request.lindex)
            {
                return false;
            }

            return true;
        }

        private static bool TryPickRequestedTymed(TYMED requestedMask, Entry entry, out TYMED picked)
        {
            picked = default;
            if (requestedMask == 0)
            {
                return false;
            }

            if ((requestedMask & TYMED.TYMED_HGLOBAL) != 0 && entry.CanProvideAs(TYMED.TYMED_HGLOBAL))
            {
                picked = TYMED.TYMED_HGLOBAL;
                return true;
            }

            if ((requestedMask & TYMED.TYMED_ISTREAM) != 0 && entry.CanProvideAs(TYMED.TYMED_ISTREAM))
            {
                picked = TYMED.TYMED_ISTREAM;
                return true;
            }

            if ((requestedMask & TYMED.TYMED_FILE) != 0 && entry.CanProvideAs(TYMED.TYMED_FILE))
            {
                picked = TYMED.TYMED_FILE;
                return true;
            }

            if ((requestedMask & TYMED.TYMED_GDI) != 0 && entry.CanProvideAs(TYMED.TYMED_GDI))
            {
                picked = TYMED.TYMED_GDI;
                return true;
            }

            if ((requestedMask & TYMED.TYMED_ENHMF) != 0 && entry.CanProvideAs(TYMED.TYMED_ENHMF))
            {
                picked = TYMED.TYMED_ENHMF;
                return true;
            }

            if ((requestedMask & TYMED.TYMED_MFPICT) != 0 && entry.CanProvideAs(TYMED.TYMED_MFPICT))
            {
                picked = TYMED.TYMED_MFPICT;
                return true;
            }

            return false;
        }


        private static IEnumerable<TYMED> ExpandTymed(TYMED mask)
        {
            if ((mask & TYMED.TYMED_HGLOBAL) != 0) yield return TYMED.TYMED_HGLOBAL;
            if ((mask & TYMED.TYMED_ISTREAM) != 0) yield return TYMED.TYMED_ISTREAM;
            if ((mask & TYMED.TYMED_FILE) != 0) yield return TYMED.TYMED_FILE;
            if ((mask & TYMED.TYMED_GDI) != 0) yield return TYMED.TYMED_GDI;
            if ((mask & TYMED.TYMED_ENHMF) != 0) yield return TYMED.TYMED_ENHMF;
            if ((mask & TYMED.TYMED_MFPICT) != 0) yield return TYMED.TYMED_MFPICT;
            if ((mask & TYMED.TYMED_ISTORAGE) != 0) yield return TYMED.TYMED_ISTORAGE;
        }

        private static byte[] CopyHGlobalToBytes(IntPtr hGlobal)
        {
            if (hGlobal == IntPtr.Zero)
            {
                return Array.Empty<byte>();
            }

            IntPtr p = GlobalLock(hGlobal);
            if (p == IntPtr.Zero)
            {
                return Array.Empty<byte>();
            }

            try
            {
                int size = (int)GlobalSize(hGlobal);
                if (size <= 0)
                {
                    return Array.Empty<byte>();
                }

                byte[] data = new byte[size];
                Marshal.Copy(p, data, 0, size);
                return data;
            }
            finally
            {
                GlobalUnlock(hGlobal);
            }
        }

        private static byte[] ReadIStreamToBytes(IntPtr streamPtr)
        {
            if (streamPtr == IntPtr.Zero)
            {
                return Array.Empty<byte>();
            }

            var stream = (IStream)Marshal.GetObjectForIUnknown(streamPtr);
            var mem = new MemoryStream();
            IntPtr readPtr = Marshal.AllocCoTaskMem(sizeof(int));

            try
            {
                stream.Seek(0, 0, IntPtr.Zero);
                byte[] buffer = new byte[81920];
                while (true)
                {
                    stream.Read(buffer, buffer.Length, readPtr);
                    int read = Marshal.ReadInt32(readPtr);
                    if (read <= 0)
                    {
                        break;
                    }

                    mem.Write(buffer, 0, read);
                }

                return mem.ToArray();
            }
            finally
            {
                Marshal.FreeCoTaskMem(readPtr);
                if (Marshal.IsComObject(stream))
                {
                    Marshal.ReleaseComObject(stream);
                }
            }
        }

        private sealed class Entry : IDisposable
        {
            private Entry(FORMATETC format, TYMED dataKind, byte[]? bytes, string? filePath, IntPtr handle)
            {
                Format = format;
                DataKind = dataKind;
                Bytes = bytes;
                FilePath = filePath;
                Handle = handle;
            }

            public FORMATETC Format { get; }
            private TYMED DataKind { get; }
            private byte[]? Bytes { get; }
            private string? FilePath { get; }
            private IntPtr Handle { get; }

            public static Entry CreateHGlobal(FORMATETC format, byte[] bytes)
            {
                format.tymed = TYMED.TYMED_HGLOBAL;
                return new Entry(format, TYMED.TYMED_HGLOBAL, bytes, null, IntPtr.Zero);
            }

            public static Entry CreateIStream(FORMATETC format, byte[] bytes)
            {
                format.tymed = TYMED.TYMED_ISTREAM;
                return new Entry(format, TYMED.TYMED_ISTREAM, bytes, null, IntPtr.Zero);
            }

            public static Entry CreateFile(FORMATETC format, string filePath)
            {
                format.tymed = TYMED.TYMED_FILE;
                return new Entry(format, TYMED.TYMED_FILE, null, filePath, IntPtr.Zero);
            }

            public static Entry CreateHandle(FORMATETC format, IntPtr handle, TYMED tymed)
            {
                format.tymed = tymed;
                return new Entry(format, tymed, null, null, handle);
            }

            public STGMEDIUM CreateMedium()
            {
                return CreateMedium(DataKind);
            }

            public STGMEDIUM CreateMedium(TYMED requested)
            {
                switch (requested)
                {
                    case TYMED.TYMED_HGLOBAL:
                        return new STGMEDIUM
                        {
                            tymed = TYMED.TYMED_HGLOBAL,
                            unionmember = Bytes is null ? IntPtr.Zero : BytesToHGlobal(Bytes),
                            pUnkForRelease = IntPtr.Zero
                        };
                    case TYMED.TYMED_ISTREAM:
                        return new STGMEDIUM
                        {
                            tymed = TYMED.TYMED_ISTREAM,
                            unionmember = Bytes is null ? IntPtr.Zero : BytesToComStream(Bytes),
                            pUnkForRelease = IntPtr.Zero
                        };
                    case TYMED.TYMED_FILE:
                        return new STGMEDIUM
                        {
                            tymed = TYMED.TYMED_FILE,
                            unionmember = FilePath is null ? IntPtr.Zero : Marshal.StringToCoTaskMemUni(FilePath),
                            pUnkForRelease = IntPtr.Zero
                        };
                    case TYMED.TYMED_GDI:
                    case TYMED.TYMED_ENHMF:
                    case TYMED.TYMED_MFPICT:
                    {
                        if (DataKind != requested)
                        {
                            throw new COMException("Unsupported medium type.", DVETymed);
                        }

                        IntPtr dup = OleDuplicateData(Handle, (uint)Format.cfFormat, 0);
                        if (dup == IntPtr.Zero)
                        {
                            throw new COMException("Failed to duplicate handle.", DVETymed);
                        }

                        return new STGMEDIUM
                        {
                            tymed = DataKind,
                            unionmember = dup,
                            pUnkForRelease = IntPtr.Zero
                        };
                    }
                    default:
                        throw new COMException("Unsupported medium type.", DVETymed);
                }
            }

            public bool CanProvideAs(TYMED requested)
            {
                if (requested == DataKind)
                {
                    return true;
                }

                return requested switch
                {
                    TYMED.TYMED_HGLOBAL => Bytes is not null,
                    TYMED.TYMED_ISTREAM => Bytes is not null,
                    TYMED.TYMED_FILE => FilePath is not null,
                    TYMED.TYMED_GDI => DataKind == TYMED.TYMED_GDI && Handle != IntPtr.Zero,
                    TYMED.TYMED_ENHMF => DataKind == TYMED.TYMED_ENHMF && Handle != IntPtr.Zero,
                    TYMED.TYMED_MFPICT => DataKind == TYMED.TYMED_MFPICT && Handle != IntPtr.Zero,
                    _ => false
                };
            }

            public void Dispose()
            {
                if (Handle == IntPtr.Zero)
                {
                    return;
                }

                switch (DataKind)
                {
                    case TYMED.TYMED_GDI:
                        DeleteObject(Handle);
                        break;
                    case TYMED.TYMED_ENHMF:
                        DeleteEnhMetaFile(Handle);
                        break;
                    case TYMED.TYMED_MFPICT:
                        DeleteMetaFile(Handle);
                        break;
                }
            }

            private static IntPtr BytesToHGlobal(byte[] data)
            {
                IntPtr h = GlobalAlloc(0x0002, (UIntPtr)data.Length);
                if (h == IntPtr.Zero)
                {
                    throw new OutOfMemoryException("GlobalAlloc failed.");
                }

                IntPtr p = GlobalLock(h);
                if (p == IntPtr.Zero)
                {
                    GlobalFree(h);
                    throw new OutOfMemoryException("GlobalLock failed.");
                }

                try
                {
                    Marshal.Copy(data, 0, p, data.Length);
                }
                finally
                {
                    GlobalUnlock(h);
                }

                return h;
            }

            private static IntPtr BytesToComStream(byte[] data)
            {
                int hr = CreateStreamOnHGlobal(IntPtr.Zero, true, out IStream stream);
                if (hr < 0)
                {
                    Marshal.ThrowExceptionForHR(hr);
                }

                stream.Write(data, data.Length, IntPtr.Zero);
                stream.Seek(0, 0, IntPtr.Zero);

                IntPtr ptr = Marshal.GetIUnknownForObject(stream);
                if (Marshal.IsComObject(stream))
                {
                    Marshal.ReleaseComObject(stream);
                }

                return ptr;
            }
        }

        private sealed class FormatEtcEnumerator : IEnumFORMATETC
        {
            private readonly FORMATETC[] _formats;
            private int _index;

            public FormatEtcEnumerator(FORMATETC[] formats)
            {
                _formats = formats;
            }

            public void Clone(out IEnumFORMATETC newEnum)
            {
                newEnum = new FormatEtcEnumerator(_formats)
                {
                    _index = _index
                };
            }

            public int Next(int celt, FORMATETC[] rgelt, int[] pceltFetched)
            {
                int copied = 0;
                while (copied < celt && _index < _formats.Length)
                {
                    rgelt[copied] = _formats[_index];
                    copied++;
                    _index++;
                }

                if (pceltFetched is { Length: > 0 })
                {
                    pceltFetched[0] = copied;
                }

                return copied == celt ? 0 : 1;
            }

            public int Reset()
            {
                _index = 0;
                return 0;
            }

            public int Skip(int celt)
            {
                _index = Math.Min(_index + celt, _formats.Length);
                return _index >= _formats.Length ? 1 : 0;
            }
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern uint RegisterClipboardFormat(string lpszFormat);

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("ole32.dll")]
    private static extern int OleGetClipboard(out IDataObject? ppDataObj);

    [DllImport("ole32.dll")]
    private static extern int OleSetClipboard(IDataObject? pDataObj);

    [DllImport("ole32.dll")]
    private static extern int OleFlushClipboard();

    [DllImport("ole32.dll")]
    private static extern int OleInitialize(IntPtr pvReserved);

    [DllImport("ole32.dll")]
    private static extern void OleUninitialize();

    [DllImport("ole32.dll")]
    private static extern void ReleaseStgMedium(ref STGMEDIUM pmedium);

    [DllImport("ole32.dll")]
    private static extern IntPtr OleDuplicateData(IntPtr hSrc, uint cfFormat, uint uiFlags);

    [DllImport("ole32.dll")]
    private static extern int CreateStreamOnHGlobal(IntPtr hGlobal, bool fDeleteOnRelease, out IStream stream);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalFree(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern UIntPtr GlobalSize(IntPtr hMem);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteMetaFile(IntPtr hMetaFile);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteEnhMetaFile(IntPtr hemf);
}

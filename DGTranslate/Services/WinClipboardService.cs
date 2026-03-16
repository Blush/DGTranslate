using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Core;

namespace DGTranslate.Services;

public class WinClipboardService : IClipboardService
{
    private const int MaxRetries = 10;
    private const int RetryDelayMs = 20;
    private const uint CfUnicodeText = 13;
    private const uint GmemMoveable = 0x0002;

    private static readonly uint HtmlFormat = RegisterClipboardFormat("HTML Format");
    private static readonly uint MarkerFormat = RegisterClipboardFormat("DGTranslate_TemporaryClipboardMarker");

    public Task<(bool ok, string? text)> ReadTextAsync()
    {
        return RunInStaAsync(() =>
        {
            try
            {
                var text = RetryClipboard(() => ReadClipboardUnicodeTextInternal());
                return (true, text);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return (false, null);
            }
        });
    }

    public Task<object?> CaptureSnapshotAsync()
    {
        return RunInStaAsync<object?>(() =>
        {
            try
            {
                return RetryClipboard(() =>
                {
                    int hr = OleGetClipboard(out var dataObject);
                    if (hr < 0)
                    {
                        Marshal.ThrowExceptionForHR(hr);
                    }
                    OleDataObjectDebugger.Dump(dataObject!, "got from the cleapbord");
                    return dataObject is null ? null : new ClipboardSnapshot(dataObject);
                });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return null;
            }
        });
    }

    public Task<bool> WriteTextAsync(string text)
    {
        return RunInStaAsync(() =>
        {
            try
            {
                return RetryClipboard(() => SetClipboardUnicodeTextInternal(text));
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return false;
            }
        });
    }

    public Task<string?> WriteTemporaryTextAsync(string text)
    {
        return RunInStaAsync<string?>(() =>
        {
            try
            {
                string token = Guid.NewGuid().ToString("N");
                bool ok = RetryClipboard(() => SetClipboardTemporaryTextInternal(text, token));
                return ok ? token : null;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return null;
            }
        });
    }

    public Task RestoreAsync(object? snapshot)
    {
        if(snapshot is IDataObject dataObject)
            OleDataObjectDebugger.Dump(dataObject!, "try to restore");
        return RunInStaAsync(() =>
        {
            try
            {
                if (snapshot is ClipboardSnapshot clipboardSnapshot)
                {
                    RetryClipboard(() => RestoreSnapshotInternal(clipboardSnapshot));
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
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
        return RunInStaAsync(async () =>
        {
            try
            {
                bool stillOwned = await ClipboardHasMarkerTokenAsync(ownershipToken);
                if (stillOwned && snapshot is ClipboardSnapshot clipboardSnapshot)
                {
                    RetryClipboard(() => RestoreSnapshotInternal(clipboardSnapshot));
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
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
                Console.Error.WriteLine(ex);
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

    private static bool SetClipboardUnicodeTextInternal(string text)
    {
        return SetClipboardTextAndMarkerInternal(text, markerToken: null);
    }

    private static bool SetClipboardTemporaryTextInternal(string text, string token)
    {
        return SetClipboardTextAndMarkerInternal(text, token);
    }

    private static bool SetClipboardTextAndMarkerInternal(string text, string? markerToken)
    {
        if (!OpenClipboard(IntPtr.Zero))
        {
            ThrowWin32Error("OpenClipboard failed.");
        }

        try
        {
            if (!EmptyClipboard())
            {
                ThrowWin32Error("EmptyClipboard failed.");
            }

            if (!SetClipboardFormatText(CfUnicodeText, text))
            {
                throw new InvalidOperationException("Failed to set Unicode text to clipboard.");
            }

            if (!string.IsNullOrEmpty(markerToken) && !SetClipboardFormatText(MarkerFormat, markerToken))
            {
                throw new InvalidOperationException("Failed to set clipboard ownership marker.");
            }

            return true;
        }
        finally
        {
            CloseClipboard();
        }
    }

    private static bool SetClipboardFormatText(uint format, string text)
    {
        IntPtr hGlobal = IntPtr.Zero;
        IntPtr pData = IntPtr.Zero;

        try
        {
            var bytes = Encoding.Unicode.GetBytes(text + '\0');
            hGlobal = GlobalAlloc(GmemMoveable, (UIntPtr)bytes.Length);
            if (hGlobal == IntPtr.Zero)
            {
                return false;
            }

            pData = GlobalLock(hGlobal);
            if (pData == IntPtr.Zero)
            {
                return false;
            }

            Marshal.Copy(bytes, 0, pData, bytes.Length);

            if (!GlobalUnlock(hGlobal))
            {
                int error = Marshal.GetLastWin32Error();
                if (error != 0)
                {
                    return false;
                }
            }

            pData = IntPtr.Zero;

            IntPtr result = SetClipboardData(format, hGlobal);
            if (result == IntPtr.Zero)
            {
                return false;
            }

            hGlobal = IntPtr.Zero;
            return true;
        }
        finally
        {
            if (pData != IntPtr.Zero)
            {
                GlobalUnlock(hGlobal);
            }

            if (hGlobal != IntPtr.Zero)
            {
                GlobalFree(hGlobal);
            }
        }
    }

    private static string? ReadClipboardUnicodeTextInternal()
    {
        if (!OpenClipboard(IntPtr.Zero))
        {
            ThrowWin32Error("OpenClipboard failed.");
        }

        try
        {
            IntPtr hGlobal = GetClipboardData(CfUnicodeText);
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
                if (size <= 0)
                {
                    return null;
                }

                byte[] data = new byte[size];
                Marshal.Copy(pData, data, 0, size);

                int length = 0;
                while (length + 1 < size && (data[length] != 0 || data[length + 1] != 0))
                {
                    length += 2;
                }

                return Encoding.Unicode.GetString(data, 0, length);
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

    private static string? ReadClipboardHtmlTextInternal()
    {
        if (!OpenClipboard(IntPtr.Zero))
        {
            ThrowWin32Error("OpenClipboard failed.");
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

    private Task<bool> ClipboardHasMarkerTokenAsync(string token)
    {
        return RunInStaAsync(() => RetryClipboard(() => ClipboardHasMarkerTokenInternal(token)));
    }

    private static bool ClipboardHasMarkerTokenInternal(string token)
    {
        if (!OpenClipboard(IntPtr.Zero))
        {
            ThrowWin32Error("OpenClipboard failed.");
        }

        try
        {
            IntPtr hGlobal = GetClipboardData(MarkerFormat);
            if (hGlobal == IntPtr.Zero)
            {
                return false;
            }

            IntPtr pData = GlobalLock(hGlobal);
            if (pData == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                int size = (int)GlobalSize(hGlobal);
                if (size <= 0)
                {
                    return false;
                }

                byte[] data = new byte[size];
                Marshal.Copy(pData, data, 0, size);

                int length = 0;
                while (length + 1 < size && (data[length] != 0 || data[length + 1] != 0))
                {
                    length += 2;
                }

                string marker = Encoding.Unicode.GetString(data, 0, length);
                return string.Equals(marker, token, StringComparison.Ordinal);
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

    private static T RetryClipboard<T>(Func<T> operation)
    {
        Exception? lastException = null;

        for (int i = 0; i < MaxRetries; i++)
        {
            try
            {
                return operation();
            }
            catch (Exception ex)
            {
                lastException = ex;
            }

            Thread.Sleep(RetryDelayMs);
        }

        if (lastException is not null)
        {
            throw lastException;
        }

        throw new InvalidOperationException("Clipboard operation failed.");
    }

    private static void ThrowWin32Error(string message)
    {
        int error = Marshal.GetLastWin32Error();
        if (error != 0)
        {
            throw new Win32Exception(error, message);
        }

        throw new InvalidOperationException(message);
    }

    private static Task<T> RunInStaAsync<T>(Func<T> action)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            return Task.FromResult(action());
        }

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var result = action();
                tcs.SetResult(result);
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        return tcs.Task;
    }

    private static Task RunInStaAsync(Func<Task> action)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            return action();
        }

        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action().GetAwaiter().GetResult();
                tcs.SetResult(true);
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        return tcs.Task;
    }

    private static Task RunInStaAsync(Action action)
    {
        return RunInStaAsync(() =>
        {
            action();
            return true;
        });
    }

    private sealed class ClipboardSnapshot : IDisposable
    {
        public ClipboardSnapshot(IDataObject dataObject)
        {
            DataObject = dataObject;
        }

        public IDataObject DataObject { get; }

        public void Dispose()
        {
            if (Marshal.IsComObject(DataObject))
            {
                Marshal.ReleaseComObject(DataObject);
            }
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern uint RegisterClipboardFormat(string lpszFormat);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("ole32.dll")]
    private static extern int OleGetClipboard(out IDataObject? ppDataObj);

    [DllImport("ole32.dll")]
    private static extern int OleSetClipboard(IDataObject? pDataObj);

    [DllImport("ole32.dll")]
    private static extern int OleFlushClipboard();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern UIntPtr GlobalSize(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalFree(IntPtr hMem);
}

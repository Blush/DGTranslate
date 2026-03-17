using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices.ComTypes;
using DGTranslate.Services;
using NUnit.Framework;

namespace DGTranslate.Tests;

#nullable enable

[TestFixture]
[Explicit("Uses real system clipboard; run manually on Windows.")]
[NonParallelizable]
[Apartment(ApartmentState.STA)]
public class ClipboardIntegrationTests
{
    private const uint CfUnicodeText = 13;
    private WinClipboardService _service = null!;
    private object? _initialSnapshot;
    private static readonly uint HtmlFormat = RegisterClipboardFormat("HTML Format");
    private static readonly uint RtfFormat = RegisterClipboardFormat("Rich Text Format");

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        EnsureWindowsOrIgnore();

        _service = new WinClipboardService();
        _initialSnapshot = await _service.CaptureSnapshotAsync();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        if (_service is null || _initialSnapshot is null)
        {
            return;
        }

        await _service.RestoreAsync(_initialSnapshot);
    }

    [SetUp]
    public void SetUp()
    {
        EnsureWindowsOrIgnore();
    }

    [Test]
    public async Task RestoreSnapshotIfOwned_RestoresPreviousClipboardText()
    {
        string original = $"ORIGINAL_{Guid.NewGuid():N}";
        string temporary = $"TEMP_{Guid.NewGuid():N}";

        Assert.That(await _service.WriteTextAsync(original), Is.True);
        var before = await _service.CaptureSnapshotAsync();
        Assert.That(before, Is.Not.Null);

        var token = await _service.WriteTemporaryTextAsync(temporary);
        Assert.That(token, Is.Not.Null.And.Not.Empty);

        await _service.RestoreSnapshotIfOwnedAsync(before, token!);
        var after = await _service.ReadTextAsync();

        Assert.That(after.ok, Is.True);
        Assert.That(after.text, Is.EqualTo(original));
    }

    [Test]
    public async Task RestoreSnapshotIfOwned_DoesNotRestore_WhenClipboardChangedByOtherWrite()
    {
        string original = $"ORIGINAL_{Guid.NewGuid():N}";
        string temporary = $"TEMP_{Guid.NewGuid():N}";
        string external = $"EXTERNAL_{Guid.NewGuid():N}";

        Assert.That(await _service.WriteTextAsync(original), Is.True);
        var before = await _service.CaptureSnapshotAsync();
        Assert.That(before, Is.Not.Null);

        var token = await _service.WriteTemporaryTextAsync(temporary);
        Assert.That(token, Is.Not.Null.And.Not.Empty);

        Assert.That(await _service.WriteTextAsync(external), Is.True);
        await _service.RestoreSnapshotIfOwnedAsync(before, token!);

        var after = await _service.ReadTextAsync();
        Assert.That(after.ok, Is.True);
        Assert.That(after.text, Is.EqualTo(external));
    }

    [Test]
    public async Task WriteTextAsync_Retries_WhenClipboardIsTemporarilyLocked()
    {
        string value = $"LOCK_TEST_{Guid.NewGuid():N}";

        var holdTask = HoldClipboardOpenAsync(120);
        bool writeOk = await _service.WriteTextAsync(value);
        await holdTask;

        var after = await _service.ReadTextAsync();
        Assert.That(writeOk, Is.True);
        Assert.That(after.ok, Is.True);
        Assert.That(after.text, Is.EqualTo(value));
    }

    [Test]
    public async Task RestoreSnapshotIfOwned_RestoresMultiFormatPayload_AndItStaysReadable()
    {
        string plain = $"plain-{Guid.NewGuid():N}";
        string html = BuildSimpleHtmlClipboardPayload(plain);
        string rtf = $@"{{\rtf1\ansi {plain}}}";

        SetClipboardFormats(new Dictionary<uint, byte[]>
        {
            [CfUnicodeText] = EncodeUnicodeNullTerminated(plain),
            [HtmlFormat] = EncodeUtf8NullTerminated(html),
            [RtfFormat] = EncodeAnsiNullTerminated(rtf)
        });

        var before = await _service.CaptureSnapshotAsync();
        Assert.That(before, Is.Not.Null);

        string temporary = $"TEMP_{Guid.NewGuid():N}";
        var token = await _service.WriteTemporaryTextAsync(temporary);
        Assert.That(token, Is.Not.Null.And.Not.Empty);

        await _service.RestoreSnapshotIfOwnedAsync(before, token!);

        Assert.That(ReadClipboardText(CfUnicodeText), Is.EqualTo(plain));
        Assert.That(ReadClipboardText(HtmlFormat), Is.EqualTo(html));
        Assert.That(ReadClipboardText(RtfFormat), Is.EqualTo(rtf));

        // Verify data remains readable after a small delay (post-dispose / flush stability).
        await Task.Delay(150);
        Assert.That(ReadClipboardText(CfUnicodeText), Is.EqualTo(plain));
        Assert.That(ReadClipboardText(HtmlFormat), Is.EqualTo(html));
        Assert.That(ReadClipboardText(RtfFormat), Is.EqualTo(rtf));
    }

    [Test]
    public async Task RestoreSnapshotIfOwned_AllowsOleConsumersToRead_HGlobal_AndIStream()
    {
        string plain = $"probe-{Guid.NewGuid():N}";
        string html = BuildSimpleHtmlClipboardPayload(plain);

        SetClipboardFormats(new Dictionary<uint, byte[]>
        {
            [CfUnicodeText] = EncodeUnicodeNullTerminated(plain),
            [HtmlFormat] = EncodeUtf8NullTerminated(html)
        });

        var before = await _service.CaptureSnapshotAsync();
        Assert.That(before, Is.Not.Null);

        var token = await _service.WriteTemporaryTextAsync($"TMP_{Guid.NewGuid():N}");
        Assert.That(token, Is.Not.Null.And.Not.Empty);

        await _service.RestoreSnapshotIfOwnedAsync(before, token!);

        int hr = OleGetClipboard(out var dataObject);
        Assert.That(hr, Is.EqualTo(0));
        Assert.That(dataObject, Is.Not.Null);

        try
        {
            var htmlHGlobal = new FORMATETC
            {
                cfFormat = unchecked((short)HtmlFormat),
                dwAspect = DVASPECT.DVASPECT_CONTENT,
                lindex = -1,
                ptd = IntPtr.Zero,
                tymed = TYMED.TYMED_HGLOBAL
            };

            int qgdHGlobal = dataObject!.QueryGetData(ref htmlHGlobal);
            Assert.That(qgdHGlobal, Is.EqualTo(0));
            dataObject.GetData(ref htmlHGlobal, out var mediumHGlobal);
            ReleaseStgMedium(ref mediumHGlobal);

            var htmlIStream = htmlHGlobal;
            htmlIStream.tymed = TYMED.TYMED_ISTREAM;
            int qgdIStream = dataObject.QueryGetData(ref htmlIStream);
            Assert.That(qgdIStream, Is.EqualTo(0));
            dataObject.GetData(ref htmlIStream, out var mediumIStream);
            ReleaseStgMedium(ref mediumIStream);
        }
        finally
        {
            if (dataObject is not null && Marshal.IsComObject(dataObject))
            {
                Marshal.ReleaseComObject(dataObject);
            }
        }
    }

    private static async Task HoldClipboardOpenAsync(int holdMs)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var timeout = Environment.TickCount64 + 2000;
                while (!OpenClipboard(IntPtr.Zero))
                {
                    if (Environment.TickCount64 > timeout)
                    {
                        tcs.SetResult(false);
                        return;
                    }

                    Thread.Sleep(10);
                }

                tcs.SetResult(true);
                Thread.Sleep(holdMs);
                CloseClipboard();
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        await tcs.Task;
    }

    private static void EnsureWindowsOrIgnore()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Assert.Ignore("Clipboard integration tests are Windows-only.");
        }
    }

    private static byte[] EncodeUnicodeNullTerminated(string text) => Encoding.Unicode.GetBytes(text + "\0");

    private static byte[] EncodeUtf8NullTerminated(string text) => Encoding.UTF8.GetBytes(text + "\0");

    private static byte[] EncodeAnsiNullTerminated(string text) => Encoding.ASCII.GetBytes(text + "\0");

    private static string BuildSimpleHtmlClipboardPayload(string text)
    {
        // Minimal CF_HTML payload enough for consumers and our read-back checks.
        return $"Version:1.0\r\nStartHTML:0000000100\r\nEndHTML:0000000200\r\nStartFragment:0000000100\r\nEndFragment:0000000200\r\n<html><body>{text}</body></html>";
    }

    private static void SetClipboardFormats(IReadOnlyDictionary<uint, byte[]> formats)
    {
        RetryClipboardNative(() =>
        {
            if (!OpenClipboard(IntPtr.Zero))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "OpenClipboard failed.");
            }

            try
            {
                if (!EmptyClipboard())
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "EmptyClipboard failed.");
                }

                foreach (var kvp in formats)
                {
                    IntPtr hGlobal = BytesToMoveableHGlobal(kvp.Value);
                    IntPtr set = SetClipboardData(kvp.Key, hGlobal);
                    if (set == IntPtr.Zero)
                    {
                        int err = Marshal.GetLastWin32Error();
                        GlobalFree(hGlobal);
                        throw new Win32Exception(err, $"SetClipboardData failed for format {kvp.Key}.");
                    }
                    // Ownership is transferred to the system on success.
                }
            }
            finally
            {
                CloseClipboard();
            }
        });
    }

    private static string? ReadClipboardText(uint format)
    {
        return RetryClipboardNative(() =>
        {
            if (!OpenClipboard(IntPtr.Zero))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "OpenClipboard failed.");
            }

            try
            {
                IntPtr hGlobal = GetClipboardData(format);
                if (hGlobal == IntPtr.Zero)
                {
                    return null;
                }

                IntPtr ptr = GlobalLock(hGlobal);
                if (ptr == IntPtr.Zero)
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

                    var bytes = new byte[size];
                    Marshal.Copy(ptr, bytes, 0, size);

                    if (format == CfUnicodeText)
                    {
                        int end = size;
                        for (int i = 0; i + 1 < size; i += 2)
                        {
                            if (bytes[i] == 0 && bytes[i + 1] == 0)
                            {
                                end = i;
                                break;
                            }
                        }

                        return Encoding.Unicode.GetString(bytes, 0, end);
                    }

                    int len = Array.IndexOf(bytes, (byte)0);
                    if (len < 0)
                    {
                        len = size;
                    }

                    return Encoding.UTF8.GetString(bytes, 0, len);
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
        });
    }

    private static IntPtr BytesToMoveableHGlobal(byte[] bytes)
    {
        IntPtr hGlobal = GlobalAlloc(0x0002, (UIntPtr)bytes.Length);
        if (hGlobal == IntPtr.Zero)
        {
            throw new OutOfMemoryException("GlobalAlloc failed.");
        }

        IntPtr ptr = GlobalLock(hGlobal);
        if (ptr == IntPtr.Zero)
        {
            GlobalFree(hGlobal);
            throw new OutOfMemoryException("GlobalLock failed.");
        }

        try
        {
            Marshal.Copy(bytes, 0, ptr, bytes.Length);
        }
        finally
        {
            GlobalUnlock(hGlobal);
        }

        return hGlobal;
    }

    private static T RetryClipboardNative<T>(Func<T> action, int retries = 20, int delayMs = 20)
    {
        Exception? last = null;
        for (int i = 0; i < retries; i++)
        {
            try
            {
                return action();
            }
            catch (Exception ex)
            {
                last = ex;
                Thread.Sleep(delayMs);
            }
        }

        throw last ?? new InvalidOperationException("Clipboard operation failed.");
    }

    private static void RetryClipboardNative(Action action, int retries = 20, int delayMs = 20)
    {
        RetryClipboardNative(() =>
        {
            action();
            return true;
        }, retries, delayMs);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterClipboardFormat(string lpszFormat);

    [DllImport("ole32.dll")]
    private static extern int OleGetClipboard(out IDataObject? ppDataObj);

    [DllImport("ole32.dll")]
    private static extern void ReleaseStgMedium(ref STGMEDIUM pmedium);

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
}

using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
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
    private WinClipboardService _service = null!;
    private object? _initialSnapshot;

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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();
}

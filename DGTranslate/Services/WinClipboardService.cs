using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Core;
using TextCopy;

namespace DGTranslate.Services;

public class WinClipboardService : IClipboardService
{
    private readonly IClipboard _clipboard = new Clipboard();

    public async Task<(bool ok, string? text, object? snapshot)> ReadTextAsync()
    {
        try
        {
            var text = await _clipboard.GetTextAsync();
            // Save the current text as a snapshot so it can be restored later
            return (true, text, text);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return (false, null, null);
        }
    }

    public async Task<bool> WriteTextAsync(string text)
    {
        try
        {
            await _clipboard.SetTextAsync(text);
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return false;
        }
    }

    public async Task RestoreAsync(object? snapshot)
    {
        if (snapshot is string text)
        {
            await WriteTextAsync(text);
        }
    }

    public bool IsHtmlFormatAvailable()
    {
        uint htmlFormat = RegisterClipboardFormat("HTML Format");
        return IsClipboardFormatAvailable(htmlFormat);
    }

    public async Task<string?> GetHtmlTextAsync()
    {
        if (!OpenClipboard(IntPtr.Zero)) return null;
        try
        {
            uint htmlFormat = RegisterClipboardFormat("HTML Format");
            IntPtr hGlobal = GetClipboardData(htmlFormat);
            if (hGlobal == IntPtr.Zero) return null;

            IntPtr pData = GlobalLock(hGlobal);
            if (pData == IntPtr.Zero) return null;

            try
            {
                // HTML data in the clipboard is usually UTF-8 encoded
                int size = (int)GlobalSize(hGlobal);
                byte[] data = new byte[size];
                Marshal.Copy(pData, data, 0, size);
                
                // Find the string terminator (null-terminator)
                int length = Array.IndexOf(data, (byte)0);
                if (length == -1) length = size;

                return System.Text.Encoding.UTF8.GetString(data, 0, length);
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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint RegisterClipboardFormat(string lpszFormat);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern UIntPtr GlobalSize(IntPtr hMem);
}

using System;
using System.Runtime.InteropServices;
using Core;

namespace DGTranslate.Services;

public sealed class WinFocusService : IFocusService
{
    public nint GetForegroundWindow() => GetForegroundWindowNative();

    public void ReturnFocus(nint hwnd)
    {
        if (hwnd != IntPtr.Zero)
        {
            SetForegroundWindow(hwnd);
        }
    }

    public string GetActiveLayout()
    {
        IntPtr foregroundWindow = GetForegroundWindowNative();
        uint threadId = GetWindowThreadProcessId(foregroundWindow, out _);
        IntPtr hkl = GetKeyboardLayout(threadId);
        
        return ((uint)hkl.ToInt64()).ToString("X8");
    }

    public void SwitchLanguage(string hklString)
    {
        if (string.IsNullOrEmpty(hklString)) return;

        IntPtr hkl = LoadKeyboardLayout(hklString, 1 /* KLF_ACTIVATE */);
        
        if (hkl == IntPtr.Zero) return;

        IntPtr foregroundWindow = GetForegroundWindowNative();
        
        if (foregroundWindow == IntPtr.Zero) return;

        // Используем SendMessage вместо PostMessage для более надежного переключения
        SendMessage(foregroundWindow, 0x0050 /* WM_INPUTLANGCHANGEREQUEST */, IntPtr.Zero, hkl);
    }

    [DllImport("user32.dll", EntryPoint = "GetForegroundWindow")]
    private static extern IntPtr GetForegroundWindowNative();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint idThread);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint Flags);
}

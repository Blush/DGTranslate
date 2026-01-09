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
        
        // HKL - это IntPtr, младшее слово которого содержит Language ID.
        // Нам нужно вернуть строку в формате "00000409", как в настройках.
        // Обычно это (uint)hkl & 0xFFFFFFFF
        return ((uint)hkl.ToInt64()).ToString("X8");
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
}

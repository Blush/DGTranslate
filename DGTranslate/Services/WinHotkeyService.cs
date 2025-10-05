// File: WinHotkeyService.cs
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using Avalonia.Threading;
using Core;
using Core.Input;

namespace DGTranslate.Services;

public sealed class WinHotkeyService : IHotkeyService, IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const int ERROR_HOTKEY_ALREADY_REGISTERED = 1409;
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    private readonly string _className = $"DGTranslate_HK_{Guid.NewGuid():N}";
    private readonly WndProc _wndProc; // держим ссылку, чтобы GC не собрал делегат
    private ushort _classAtom;
    private IntPtr _hwnd;
    private bool _disposed;

    private int _nextId;
    private readonly Dictionary<int, Action> _callbacks = new();

    public WinHotkeyService()
    {
        _wndProc = WndProcImpl;
        RegisterWindowClass();
        CreateMessageOnlyWindow();
    }

    public void Register(Hotkey key, Action callback)
    {
        EnsureAlive();

        var mods = MapModifiers(key.Modifiers); // MOD_* битовая маска WinAPI
        var vk = (uint)key.Key;                 // KeyCode совпадает с VK_*
        var id = Interlocked.Increment(ref _nextId);

        if (!RegisterHotKey(_hwnd, id, mods, vk))
        {
            var err = Marshal.GetLastWin32Error();
            if (err == ERROR_HOTKEY_ALREADY_REGISTERED)
                throw new InvalidOperationException($"Комбинация уже занята: {key}");
            throw new Win32Exception(err, $"RegisterHotKey failed for {key}");
        }

        _callbacks[id] = callback;
    }

    public void UnregisterAll()
    {
        EnsureAlive();
        foreach (var id in _callbacks.Keys)
            UnregisterHotKey(_hwnd, id);
        _callbacks.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try { UnregisterAll(); } catch { /* ignore */ }

        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }

        if (_classAtom != 0)
        {
            UnregisterClass(_className, GetModuleHandle(null));
            _classAtom = 0;
        }
    }

    // ---------- внутренности ----------

    private static uint MapModifiers(HotkeyModifiers m)
    {
        // MOD_* из WinAPI:
        // ALT=0x0001, CONTROL=0x0002, SHIFT=0x0004, WIN=0x0008
        uint v = 0;
        if ((m & HotkeyModifiers.Alt)   != 0) v |= 0x0001;
        if ((m & HotkeyModifiers.Ctrl)  != 0) v |= 0x0002;
        if ((m & HotkeyModifiers.Shift) != 0) v |= 0x0004;
        if ((m & HotkeyModifiers.Win)   != 0) v |= 0x0008;
        return v;
    }

    private void RegisterWindowClass()
    {
        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = _wndProc,
            hInstance = GetModuleHandle(null),
            lpszClassName = _className
        };
        _classAtom = RegisterClassEx(ref wc);
        if (_classAtom == 0)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "RegisterClassEx failed");
    }

    private void CreateMessageOnlyWindow()
    {
        _hwnd = CreateWindowEx(
            0,
            _className,
            "DGTranslateHotkeySink",
            0,
            0, 0, 0, 0,
            HWND_MESSAGE,
            IntPtr.Zero,
            GetModuleHandle(null),
            IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateWindowEx failed");
    }

    private IntPtr WndProcImpl(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_HOTKEY)
        {
            var id = wParam.ToInt32();
            if (_callbacks.TryGetValue(id, out var cb))
            {
                // Выполняем колбэк на UI-диспетчере Avalonia (безопасно для UI)
                Dispatcher.UIThread.Post(() =>
                {
                    try { cb(); } catch { /* лог по желанию */ }
                });
                return IntPtr.Zero;
            }
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void EnsureAlive()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(WinHotkeyService));
    }

    // ---------- P/Invoke ----------

    private delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public uint cbSize;
        public uint style;
        public WndProc lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool UnregisterClass(string lpClassName, IntPtr hInstance);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(
        int dwExStyle, string lpClassName, string lpWindowName, int dwStyle,
        int X, int Y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Options;
using Avalonia.Threading;
using Core;
using Core.Input;

namespace DGTranslate.Services;

public sealed class WinKeyboardHookService : IHotkeyService, IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int VK_LCONTROL = 0xA2;
    private const int VK_RCONTROL = 0xA3;
    private const int VK_CONTROL = 0x11;
    private const int VK_LSHIFT = 0xA0;
    private const int VK_RSHIFT = 0xA1;
    private const int VK_SHIFT = 0x10;
    private const int VK_LMENU = 0xA4; // Alt
    private const int VK_RMENU = 0xA5;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;
    
    private const int WM_INPUTLANGCHANGEREQUEST = 0x0050;
    private const int KLF_ACTIVATE = 0x00000001;

    private readonly LowLevelKeyboardProc _proc;
    private IntPtr _hookId = IntPtr.Zero;
    private readonly List<(Hotkey Hotkey, Action Callback)> _registeredHotkeys = new();
    private Action? _doubleCtrlCallback;
    private readonly KeyboardOptions _options;

    private DateTime _lastCtrlPress = DateTime.MinValue;
    private bool _ctrlWaiting = false;

    public WinKeyboardHookService(IOptions<KeyboardOptions> options)
    {
        _options = options.Value;
        _proc = HookCallback;
        _hookId = SetHook(_proc);
    }

    public void Register(Hotkey key, Action callback)
    {
        if (key.Key == 0 && key.Modifiers == HotkeyModifiers.None)
        {
            _doubleCtrlCallback = callback;
        }
        else
        {
            _registeredHotkeys.Add((key, callback));
        }
    }

    public void UnregisterAll()
    {
        _doubleCtrlCallback = null;
        _registeredHotkeys.Clear();
    }

    private IntPtr SetHook(LowLevelKeyboardProc proc)
    {
        using (Process curProcess = Process.GetCurrentProcess())
        using (ProcessModule curModule = curProcess.MainModule!)
        {
            return SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(curModule.ModuleName), 0);
        }
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private static HotkeyModifiers GetCurrentModifiers()
    {
        HotkeyModifiers mods = HotkeyModifiers.None;
        if ((GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0) mods |= HotkeyModifiers.Ctrl;
        if ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0) mods |= HotkeyModifiers.Shift;
        if ((GetAsyncKeyState(VK_LMENU) & 0x8000) != 0 || (GetAsyncKeyState(VK_RMENU) & 0x8000) != 0) mods |= HotkeyModifiers.Alt;
        if ((GetAsyncKeyState(VK_LWIN) & 0x8000) != 0 || (GetAsyncKeyState(VK_RWIN) & 0x8000) != 0) mods |= HotkeyModifiers.Win;
        return mods;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
        {
            var kbd = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            int vkCode = (int)kbd.vkCode;
            // Флаг 0x10 в flags означает, что клавиша была нажата ранее (автоповтор)
            bool isRepeat = (kbd.flags & 0x10) != 0;
            
            // 1. Проверяем обычные хоткеи (хоткеи обычно не должны срабатывать на автоповтор)
            if (!isRepeat)
            {
                var currentMods = GetCurrentModifiers();
                foreach (var (hotkey, callback) in _registeredHotkeys)
                {
                    if ((int)hotkey.Key == vkCode && hotkey.Modifiers == currentMods)
                    {
                        Dispatcher.UIThread.Post(() => callback());
                    }
                }
            }

            // 2. Проверяем Double Ctrl
            bool isLCtrl = vkCode == VK_LCONTROL;
            bool isRCtrl = vkCode == VK_RCONTROL;
            bool isCtrl = isLCtrl || isRCtrl || vkCode == VK_CONTROL;

            if (isCtrl)
            {
                if (isRepeat) return CallNextHookEx(_hookId, nCode, wParam, lParam);

                var now = DateTime.UtcNow;
                double diff = (_lastCtrlPress == DateTime.MinValue) ? double.MaxValue : (now - _lastCtrlPress).TotalMilliseconds;
                
                Console.WriteLine($"[DEBUG_LOG] Ctrl pressed: vkCode={vkCode:X}, isLCtrl={isLCtrl}, isRCtrl={isRCtrl}, diff={diff:F0}ms, waiting={_ctrlWaiting}");

                if (diff > 50 && diff < 500 && _ctrlWaiting)
                {
                    Console.WriteLine("[DEBUG_LOG] Double Ctrl detected!");
                    _ctrlWaiting = false;
                    _lastCtrlPress = DateTime.MinValue;

                    if (_doubleCtrlCallback != null)
                    {
                        Dispatcher.UIThread.Post(() => _doubleCtrlCallback());
                    }
                }
                else
                {
                    if (isLCtrl) SwitchLanguage(_options.LeftCtrlLanguage);
                    else if (isRCtrl) SwitchLanguage(_options.RightCtrlLanguage);

                    _ctrlWaiting = true;
                    _lastCtrlPress = now;
                }
            }
            else
            {
                _ctrlWaiting = false;
                _lastCtrlPress = DateTime.MinValue;
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private void SwitchLanguage(string hklString)
    {
        if (string.IsNullOrEmpty(hklString)) return;

        Console.WriteLine($"[DEBUG_LOG] SwitchLanguage called: {hklString}");
        IntPtr hkl = LoadKeyboardLayout(hklString, KLF_ACTIVATE);
        if (hkl == IntPtr.Zero)
        {
            Console.WriteLine($"[DEBUG_LOG] LoadKeyboardLayout failed for {hklString}");
            return;
        }

        IntPtr foregroundWindow = GetForegroundWindow();
        if (foregroundWindow == IntPtr.Zero)
        {
            Console.WriteLine("[DEBUG_LOG] GetForegroundWindow returned Zero");
            return;
        }

        Console.WriteLine($"[DEBUG_LOG] PostMessage WM_INPUTLANGCHANGEREQUEST to {foregroundWindow:X} with HKL {hkl:X}");
        PostMessage(foregroundWindow, WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, hkl);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint Flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    public void Dispose()
    {
        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);
}

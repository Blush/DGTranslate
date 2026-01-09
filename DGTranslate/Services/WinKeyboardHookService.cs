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
    private const int VK_PAUSE = 0x13;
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
    private Action? _breakCallback;
    private readonly KeyboardOptions _options;

    private DateTime _lastCtrlPress = DateTime.MinValue;
    private int _lastCtrlVk = 0;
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
        else if (key.Key == KeyCode.Pause && key.Modifiers == HotkeyModifiers.None)
        {
            _breakCallback = callback;
        }
        else
        {
            _registeredHotkeys.Add((key, callback));
        }
    }

    public void UnregisterAll()
    {
        _doubleCtrlCallback = null;
        _breakCallback = null;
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
            bool isRepeat = (kbd.flags & 0x10) != 0;
            
            bool isLCtrl = vkCode == VK_LCONTROL;
            bool isRCtrl = vkCode == VK_RCONTROL;
            bool isCtrl = isLCtrl || isRCtrl || vkCode == VK_CONTROL;

            // 1. Проверяем обычные хоткеи
            if (!isRepeat)
            {
                var currentMods = GetCurrentModifiers();

                if (vkCode == VK_PAUSE && currentMods == HotkeyModifiers.None)
                {
                    if (_breakCallback != null)
                    {
                        System.Console.WriteLine("[DEBUG_LOG] WinKeyboardHookService: Break detected, executing callback");
                        Dispatcher.UIThread.Post(() => _breakCallback());
                        return (IntPtr)1; // Блокируем Pause
                    }
                }

                foreach (var (hotkey, callback) in _registeredHotkeys)
                {
                    if ((int)hotkey.Key == vkCode && hotkey.Modifiers == currentMods)
                    {
                        Dispatcher.UIThread.Post(() => callback());
                    }
                }
            }

            // 2. Логика переключения языка и Double Ctrl
            if (isCtrl)
            {
                if (isRepeat) return CallNextHookEx(_hookId, nCode, wParam, lParam);

                // "Чистое" нажатие: не должны быть нажаты Shift, Alt или Win
                var mods = GetCurrentModifiers();
                bool isClean = (mods & ~HotkeyModifiers.Ctrl) == HotkeyModifiers.None;

                if (!isClean)
                {
                    _ctrlWaiting = false;
                    _lastCtrlPress = DateTime.MinValue;
                    return CallNextHookEx(_hookId, nCode, wParam, lParam);
                }

                var now = DateTime.UtcNow;
                double diff = (_lastCtrlPress == DateTime.MinValue) ? 9999 : (now - _lastCtrlPress).TotalMilliseconds;
                
                if (diff > 50 && diff < 500 && _ctrlWaiting && _lastCtrlVk == vkCode)
                {
                    _ctrlWaiting = false;
                    _lastCtrlPress = DateTime.MinValue;
                    _lastCtrlVk = 0;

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
                    _lastCtrlVk = vkCode;
                }
            }
            else
            {
                // Если нажата любая другая клавиша, сбрасываем ожидание Double Ctrl
                _ctrlWaiting = false;
                _lastCtrlPress = DateTime.MinValue;
                _lastCtrlVk = 0;
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private void SwitchLanguage(string hklString)
    {
        if (string.IsNullOrEmpty(hklString)) return;

        IntPtr hkl = LoadKeyboardLayout(hklString, KLF_ACTIVATE);
        if (hkl == IntPtr.Zero) return;

        IntPtr foregroundWindow = GetForegroundWindow();
        if (foregroundWindow == IntPtr.Zero) return;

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

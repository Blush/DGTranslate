using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Options;
using Avalonia.Threading;
using Core;
using Core.Input;
using DGTranslate.Services.HotkeyHandlers;

namespace DGTranslate.Services;

public static class KeyboardConstants
{
    public const int WH_KEYBOARD_LL = 13;        // 13
    public const int WM_KEYDOWN = 0x0100;        // 256
    public const int WM_SYSKEYDOWN = 0x0104;     // 260
    public const int VK_LCONTROL = 0xA2;         // 162
    public const int VK_RCONTROL = 0xA3;         // 163
    public const int VK_CONTROL = 0x11;          // 17
    public const int VK_LSHIFT = 0xA0;           // 160
    public const int VK_RSHIFT = 0xA1;           // 161
    public const int VK_SHIFT = 0x10;            // 16
    public const int VK_PAUSE = 0x13;            // 19
    public const int VK_LMENU = 0xA4;             // 164 (Alt)
    public const int VK_RMENU = 0xA5;             // 165 (Alt)
    public const int VK_LWIN = 0x5B;              // 91
    public const int VK_RWIN = 0x5C;              // 92
    
    public const int WM_INPUTLANGCHANGEREQUEST = 0x0050;
    public const int KLF_ACTIVATE = 0x00000001;
}

public sealed class WinKeyboardHookService : IHotkeyService, IDisposable
{
    private readonly LowLevelKeyboardProc _proc;
    private IntPtr _hookId = IntPtr.Zero;
    private readonly List<(Hotkey Hotkey, Action Callback)> _registeredHotkeys = new();
    private Action? _doubleCtrlCallback;
    private Action? _breakCallback;
    private readonly KeyboardOptions _options;

    private DateTime _lastCtrlPress = DateTime.MinValue;
    private int _lastCtrlVk = 0;
    private bool _ctrlWaiting = false;

    private readonly IFocusService _focusService;

    public WinKeyboardHookService(IOptions<KeyboardOptions> options, IFocusService focusService)
    {
        _options = options.Value;
        _focusService = focusService;
        _proc = HookCallback;
        _hookId = SetHook(_proc);
    }

    public void Register(Hotkey key, Action callback)
    {
        if (key is { KeyCode: 0, Modifiers: HotkeyModifiers.None })
        {
            _doubleCtrlCallback = callback;
        }
        else if (key is { KeyCode: KeyboardConstants.VK_PAUSE, Modifiers: HotkeyModifiers.None })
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
            return SetWindowsHookEx(KeyboardConstants.WH_KEYBOARD_LL, proc, GetModuleHandle(curModule.ModuleName), 0);
        }
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private static HotkeyModifiers GetCurrentModifiers()
    {
        HotkeyModifiers mods = HotkeyModifiers.None;

        bool lCtrl = (GetAsyncKeyState(KeyboardConstants.VK_LCONTROL) & 0x8000) != 0;
        bool rCtrl = (GetAsyncKeyState(KeyboardConstants.VK_RCONTROL) & 0x8000) != 0;
        bool lShift = (GetAsyncKeyState(KeyboardConstants.VK_LSHIFT) & 0x8000) != 0;
        bool rShift = (GetAsyncKeyState(KeyboardConstants.VK_RSHIFT) & 0x8000) != 0;
        bool lAlt = (GetAsyncKeyState(KeyboardConstants.VK_LMENU) & 0x8000) != 0;
        bool rAlt = (GetAsyncKeyState(KeyboardConstants.VK_RMENU) & 0x8000) != 0;
        bool lWin = (GetAsyncKeyState(KeyboardConstants.VK_LWIN) & 0x8000) != 0;
        bool rWin = (GetAsyncKeyState(KeyboardConstants.VK_RWIN) & 0x8000) != 0;

        // Ctrl
        if (lCtrl || rCtrl)
            mods |= HotkeyModifiers.Ctrl;

        // Shift
        if (lShift || rShift)
            mods |= HotkeyModifiers.Shift;

        // Alt (exclude AltGr!)
        bool isAltGr = rAlt && lCtrl;
        if ((lAlt || rAlt) && !isAltGr)
            mods |= HotkeyModifiers.Alt;

        // Win
        if (lWin || rWin)
            mods |= HotkeyModifiers.Win;

        return mods;
    }


    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == (IntPtr)KeyboardConstants.WM_KEYDOWN || wParam == (IntPtr)KeyboardConstants.WM_SYSKEYDOWN))
        {
            var kbd = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            int vkCode = (int)kbd.vkCode;
            bool isRepeat = (kbd.flags & 0x10) != 0;
            bool isLAlt = vkCode == KeyboardConstants.VK_LMENU;
            bool isRAlt = vkCode == KeyboardConstants.VK_RMENU;
            bool isLCtrl = vkCode == KeyboardConstants.VK_LCONTROL;
            bool isRCtrl = vkCode == KeyboardConstants.VK_RCONTROL;
            bool isCtrl = isLCtrl || isRCtrl || vkCode == KeyboardConstants.VK_CONTROL;
            
            var mods = GetCurrentModifiers();
            var handlers = _registeredHotkeys.Select(hotkey =>
                new HotkeyHandlerSimple(mods, hotkey.Hotkey, hotkey.Callback, kbd))
                .OfType<HotkeyHandlerBase>()
                .ToList(); 
            handlers.Add(new HotkeyHandlerBreak(mods, _breakCallback, kbd));
            if (_options.AllowSwitchLanguage && _doubleCtrlCallback != null)
            {
                handlers.Add(new HotkeyHandlerDoubleControl(_options, mods,
                    () => { Dispatcher.UIThread.Post(() => _doubleCtrlCallback()); }, kbd));
            }
            if (_options.AllowSwitchLanguage)
            {
                switch (_options.SwitchLanguageScheme)
                {
                    case SwitchLanguageScheme.DualControl:
                    {
                        handlers.Add(new HotkeyHandlerSimple(mods, new Hotkey(HotkeyModifiers.None, KeyboardConstants.VK_LCONTROL),
                            () => _focusService.SwitchLanguage(_options.LeftKeyLanguage), kbd));
                        handlers.Add(new HotkeyHandlerSimple(mods, new Hotkey(HotkeyModifiers.None, KeyboardConstants.VK_RCONTROL),
                            () => _focusService.SwitchLanguage(_options.RightKeyLanguage), kbd));
                        break;
                    }
                    case SwitchLanguageScheme.DualControlShift:
                    {
                        handlers.Add(new HotkeyHandlerSimple(mods, new Hotkey(HotkeyModifiers.Shift, KeyboardConstants.VK_LCONTROL),
                            () => _focusService.SwitchLanguage(_options.LeftKeyLanguage), kbd));
                        handlers.Add(new HotkeyHandlerSimple(mods, new Hotkey(HotkeyModifiers.Shift, KeyboardConstants.VK_RCONTROL),
                            () => _focusService.SwitchLanguage(_options.RightKeyLanguage), kbd));
                        handlers.Add(new HotkeyHandlerSimple(mods, new Hotkey(HotkeyModifiers.Ctrl, KeyboardConstants.VK_LSHIFT),
                            () => _focusService.SwitchLanguage(_options.LeftKeyLanguage), kbd));
                        handlers.Add(new HotkeyHandlerSimple(mods, new Hotkey(HotkeyModifiers.Ctrl, KeyboardConstants.VK_RSHIFT),
                            () => _focusService.SwitchLanguage(_options.RightKeyLanguage), kbd));
                        break;
                    }
                }
            }
            
            foreach (var handler in handlers)
            {
                handler.Handle();
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private void ApplySwitchLanguageScheme(SwitchLanguageScheme scheme, bool isLCtrl, bool isRCtrl)
    {
        if (_options.AllowSwitchLanguage && _options.SwitchLanguageScheme == scheme)
        {
            if (isLCtrl) _focusService.SwitchLanguage(_options.LeftKeyLanguage);
            else if (isRCtrl) _focusService.SwitchLanguage(_options.RightKeyLanguage);
        }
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

[StructLayout(LayoutKind.Sequential)]
public struct KBDLLHOOKSTRUCT
{
    public uint vkCode;
    public uint scanCode;
    public uint flags;
    public uint time;
    public IntPtr dwExtraInfo;
}

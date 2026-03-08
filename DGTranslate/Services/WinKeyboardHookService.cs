using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Core;
using Core.Input;
using DGTranslate.Services.HotkeyHandlers;
using DGTranslate.Resources;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Threading;
using System.Threading.Tasks;

namespace DGTranslate.Services;

public static class KeyboardConstants
{
    public const int WH_KEYBOARD_LL = 13;        // 13 (Low-Level Keyboard Hook)
    public const int WM_KEYDOWN = 0x0100;        // 256 (Key Down)
    public const int WM_SYSKEYDOWN = 0x0104;     // 260 (System Key Down)
    public const int WM_KEYUP = 0x0101;          // 257 (Key Up)
    public const int WM_SYSKEYUP = 0x0105;       // 261 (System Key Up)
    public const int VK_LCONTROL = 0xA2;         // 162 (Left Ctrl)
    public const int VK_RCONTROL = 0xA3;         // 163 (Right Ctrl)
    public const int VK_CONTROL = 0x11;          // 17 (Ctrl)
    public const int VK_LSHIFT = 0xA0;           // 160 (Left Shift)
    public const int VK_RSHIFT = 0xA1;           // 161 (Right Shift)
    public const int VK_SHIFT = 0x10;            // 16 (Shift)
    public const int VK_PAUSE = 0x13;            // 19 (Pause)
    public const int VK_LMENU = 0xA4;             // 164 (Left Alt)
    public const int VK_RMENU = 0xA5;             // 165 (Right Alt)
    public const int VK_MENU = 0x12;              // 18 (Alt)
    public const int VK_LWIN = 0x5B;              // 91 (Left Win)
    public const int VK_RWIN = 0x5C;              // 92 (Right Win)
}

public sealed class WinKeyboardHookService : IHostedService, IDisposable, IHotkeyHandlerReloader
{
    private static readonly TimeSpan PressedKeyTtl = TimeSpan.FromSeconds(2);
    private List<HotkeyHandlerBase> _handlers = new();
    private bool _handlersInitialized;
    private readonly LowLevelKeyboardProc _proc;
    private IntPtr _hookId = IntPtr.Zero;
    private readonly Dictionary<uint, DateTime> _pressedKeys = new();
    private readonly IHotkeyHandlerFactory _handlerFactory;
    private readonly IEnumerable<IHotkeyProvider> _providers;
    private readonly IUiAlertService _alertService;
    private readonly ILogger<WinKeyboardHookService> _logger;

    public WinKeyboardHookService(
        IHotkeyHandlerFactory handlerFactory,
        IEnumerable<IHotkeyProvider> providers,
        IUiAlertService alertService,
        ILogger<WinKeyboardHookService> logger)
    {
        _handlerFactory = handlerFactory;
        _providers = providers;
        _alertService = alertService;
        _logger = logger;
        _proc = HookCallback;
    }

    private void InitHandlers()
    {
        if (_handlersInitialized) return;
        _handlersInitialized = true;

        foreach (var provider in _providers)
            AddRegistrations(provider.GetHotkeys());
    }

    public void ReloadHandlers()
    {
        var handlers = new List<HotkeyHandlerBase>();
        foreach (var provider in _providers)
        {
            foreach (var registration in provider.GetHotkeys())
            {
                var handler = _handlerFactory.Create(registration.Trigger, registration.Callback);
                if (handler != null)
                    handlers.Add(handler);
            }
        }
        handlers.Sort((a, b) => b.Priority.CompareTo(a.Priority));
        _handlers = handlers;
    }


    private IntPtr SetHook(LowLevelKeyboardProc proc)
    {
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule!;
        return SetWindowsHookEx(KeyboardConstants.WH_KEYBOARD_LL, proc, GetModuleHandle(curModule.ModuleName), 0);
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

    internal static HotkeyModifiers NormalizeModifiersForEvent(HotkeyModifiers mods, uint vkCode, bool isKeyDown)
    {
        if (vkCode == KeyboardConstants.VK_LCONTROL || vkCode == KeyboardConstants.VK_RCONTROL || vkCode == KeyboardConstants.VK_CONTROL)
            return mods & ~HotkeyModifiers.Ctrl;
        if (vkCode == KeyboardConstants.VK_LSHIFT || vkCode == KeyboardConstants.VK_RSHIFT || vkCode == KeyboardConstants.VK_SHIFT)
            return mods & ~HotkeyModifiers.Shift;
        if (vkCode == KeyboardConstants.VK_LMENU || vkCode == KeyboardConstants.VK_RMENU || vkCode == KeyboardConstants.VK_MENU)
            return mods & ~HotkeyModifiers.Alt;
        if (vkCode == KeyboardConstants.VK_LWIN || vkCode == KeyboardConstants.VK_RWIN)
            return mods & ~HotkeyModifiers.Win;
        return mods;
    }

    private static bool IsCharacterKey(uint vkCode)
    {
        return (vkCode >= 0x30 && vkCode <= 0x39) ||   // 0-9
               (vkCode >= 0x41 && vkCode <= 0x5A) ||   // A-Z
               (vkCode >= 0x60 && vkCode <= 0x69) ||   // Numpad 0-9
               vkCode == 0x6A ||                       // Numpad *
               vkCode == 0x6B ||                       // Numpad +
               vkCode == 0x6D ||                       // Numpad -
               vkCode == 0x6E ||                       // Numpad .
               vkCode == 0x6F ||                       // Numpad /
               (vkCode >= 0xBA && vkCode <= 0xC0) ||   // OEM 1-7
               (vkCode >= 0xDB && vkCode <= 0xDF) ||   // OEM 4-8
               vkCode == 0x20;                         // Space
    }

    private void PurgeExpiredPressedKeys(DateTime now)
    {
        if (_pressedKeys.Count == 0) return;
        var expired = new List<uint>();
        foreach (var item in _pressedKeys)
        {
            if (item.Value <= now)
            {
                _logger.LogDebug("Purging expired pressed key {VkCode}", item.Key);
                expired.Add(item.Key);
            }
        }
        foreach (var key in expired)
            _pressedKeys.Remove(key);
    }

    private IReadOnlySet<uint> GetActivePressedKeys(DateTime now)
    {
        PurgeExpiredPressedKeys(now);
        return _pressedKeys.Count == 0 ? new HashSet<uint>() : new HashSet<uint>(_pressedKeys.Keys);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        InitHandlers();
        
        bool isKeyDown = wParam == (IntPtr)KeyboardConstants.WM_KEYDOWN ||
                         wParam == (IntPtr)KeyboardConstants.WM_SYSKEYDOWN;
        bool isKeyUp = wParam == (IntPtr)KeyboardConstants.WM_KEYUP ||
                       wParam == (IntPtr)KeyboardConstants.WM_SYSKEYUP;

        if (nCode >= 0 && (isKeyDown || isKeyUp))
        {
            var kbd = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            var mods = NormalizeModifiersForEvent(GetCurrentModifiers(), kbd.vkCode, isKeyDown);
            var isCharacterKey = IsCharacterKey(kbd.vkCode);
            var now = DateTime.UtcNow;

            if (isKeyDown)
            {
                if (!isCharacterKey)
                    _pressedKeys[kbd.vkCode] = now.Add(PressedKeyTtl);
            }
            else
            {
                _pressedKeys.Remove(kbd.vkCode);
            }

            var pressedKeysSnapshot = GetActivePressedKeys(now);

            // handle
            foreach (var handler in _handlers)
            {
                // Place more complex handlers above simpler ones so only one runs
                try
                {
                    if (handler.Handle(mods, kbd, isKeyDown, isCharacterKey, pressedKeysSnapshot))
                    {
                        _logger.LogDebug("Hotkey handler handled by {HandlerType}", handler.GetType().Name);
                        break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Hotkey handler failed. vkCode={VkCode} isKeyDown={IsKeyDown} mods={Mods} isCharacterKey={IsCharacterKey}",
                        kbd.vkCode,
                        isKeyDown,
                        mods,
                        isCharacterKey);
                }
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private void AddHandler(HotkeyHandlerBase handler)
    {
        _handlers.Add(handler);
        _handlers.Sort((a, b) => b.Priority.CompareTo(a.Priority));
    }

    private void AddRegistrations(IEnumerable<HotkeyRegistration> registrations)
    {
        foreach (var registration in registrations)
        {
            var handler = _handlerFactory.Create(registration.Trigger, registration.Callback);
            if (handler != null)
                AddHandler(handler);
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_hookId == IntPtr.Zero)
            _hookId = SetHook(_proc);
        if (_hookId == IntPtr.Zero)
        {
            _alertService.ShowError(
                AppResources.GetString("Alert_KeyboardHookTitle", "Keyboard Hook Error"),
                AppResources.GetString("Alert_KeyboardHookMessage", "Failed to register global hotkeys."));
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Dispose();
        return Task.CompletedTask;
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

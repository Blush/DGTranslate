using System;
using Core;
using Core.Input;
using Microsoft.Extensions.Options;

namespace DGTranslate.Services.HotkeyHandlers;

public class HotkeyHandlerDoubleControl: HotkeyHandlerBase
{
    private const int MIN_DOUBLE_DIFF = 50;
    private static DateTime _lastCtrlPress = DateTime.MinValue;
    private readonly KeyboardOptions _options;
    public HotkeyHandlerDoubleControl(KeyboardOptions options, Action? action) : base(action)
    {
        _options = options;
    }

    private bool IsClearControl(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd)
    {
        if (mods != HotkeyModifiers.None) return false;
        int vkCode = (int)kbd.vkCode;
        bool isLCtrl = vkCode == KeyboardConstants.VK_LCONTROL;
        bool isRCtrl = vkCode == KeyboardConstants.VK_RCONTROL;
        return isLCtrl || isRCtrl || vkCode == KeyboardConstants.VK_CONTROL;
    }
    
    protected override bool ReadyToGo(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd)
    {
        if (IsGenerated(kbd)) return false;
        var isCtrl = IsClearControl(mods, kbd);
        var diff = (DateTime.UtcNow - _lastCtrlPress).TotalMilliseconds;  
        if (isCtrl)
        {
            if (diff > MIN_DOUBLE_DIFF && diff < _options.DoubleCtrlDelayMs)
            {
                return true;
            }
        }
        return false;
    }

    public override void Handle(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd)
    {
        if (ReadyToGo(mods, kbd))
        {
            _lastCtrlPress = DateTime.MinValue;
            action?.Invoke();
        }
        else if (IsClearControl(mods, kbd))
        {
            _lastCtrlPress = DateTime.UtcNow;
        }
    }
}
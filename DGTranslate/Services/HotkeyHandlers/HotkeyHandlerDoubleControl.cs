using System;
using System.Collections.Generic;
using Core;
using Core.Input;
using Microsoft.Extensions.Options;

namespace DGTranslate.Services.HotkeyHandlers;

public class HotkeyHandlerDoubleControl: HotkeyHandlerBase
{
    private const int MIN_DOUBLE_DIFF = 50;
    private DateTime _lastCtrlPress = DateTime.MinValue;
    private uint _lastKeyCodePressed;
    private readonly KeyboardOptions _options;
    public HotkeyHandlerDoubleControl(KeyboardOptions options, Action? action) : base(action)
    {
        _options = options;
    }

    public override int Priority => 100;

    protected override HotkeyModifiers ExpectedModifiers => HotkeyModifiers.None;

    private bool IsClearControl(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd)
    {
        if (mods != HotkeyModifiers.None) return false;
        int vkCode = (int)kbd.vkCode;
        bool isLCtrl = vkCode == KeyboardConstants.VK_LCONTROL;
        bool isRCtrl = vkCode == KeyboardConstants.VK_RCONTROL;
        return isLCtrl || isRCtrl || vkCode == KeyboardConstants.VK_CONTROL;
    }
    
    protected override bool CheckReadyToGo(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd)
    {
        if (IsGenerated(kbd)) return false;
        var isCtrl = IsClearControl(mods, kbd);
        var diff = (DateTime.UtcNow - _lastCtrlPress).TotalMilliseconds;  
        if (isCtrl)
        {
            if (_lastKeyCodePressed == kbd.vkCode && diff > MIN_DOUBLE_DIFF && diff < _options.DoubleCtrlDelayMs)
            {
                return true;
            }
        }
        return false;
    }

    protected override bool IsExpectedNonModifierKey(uint vkCode) => IsCtrlKey(vkCode);

    private void ResetState()
    {
        _lastCtrlPress = DateTime.MinValue;
        _lastKeyCodePressed = 0;
    }

    // Override to set _lastCtrlPress outside CheckReadyToGo
    public override bool Handle(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd, bool isKeyDown, bool isCharacterKey, IReadOnlySet<uint> pressedKeys)
    {
        if (!isKeyDown) return false;
        if (HasUnexpectedPressedKeys(pressedKeys, ExpectedModifiers))
        {
            ResetState();
            return false;
        }

        if (!IsClearControl(mods, kbd) && _lastCtrlPress != DateTime.MinValue)
        {
            ResetState();
            return false;
        }

        if (CheckReadyToGo(mods, kbd))
        {
            ResetState();
            action?.Invoke();
            return true;
        }
        
        if (IsClearControl(mods, kbd))
        {
            _lastCtrlPress = DateTime.UtcNow;
            _lastKeyCodePressed = kbd.vkCode;
        }

        return false;
    }
}

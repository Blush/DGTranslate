using System;
using System.Collections.Generic;
using Core;
using Core.Input;

namespace DGTranslate.Services.HotkeyHandlers;

public class HotkeyHandlerDoubleControl: HotkeyHandlerBase
{
    private const int MIN_DOUBLE_DIFF = 50;
    private DateTime _lastTapReleasedAt = DateTime.MinValue;
    private uint _lastTapKeyCode;
    private bool _isCtrlDown;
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
        if (!IsClearControl(mods, kbd)) return false;
        if (_lastTapReleasedAt == DateTime.MinValue) return false;

        var diff = (DateTime.UtcNow - _lastTapReleasedAt).TotalMilliseconds;
        if (_lastTapKeyCode == kbd.vkCode &&
            diff > MIN_DOUBLE_DIFF &&
            diff < _options.DoubleCtrlDelayMs)
        {
            return true;
        }

        if (diff >= _options.DoubleCtrlDelayMs)
        {
            _lastTapReleasedAt = DateTime.MinValue;
            _lastTapKeyCode = 0;
        }

        return false;
    }

    protected override bool IsExpectedNonModifierKey(uint vkCode) => IsCtrlKey(vkCode);

    private void ResetState()
    {
        _lastTapReleasedAt = DateTime.MinValue;
        _lastTapKeyCode = 0;
        _isCtrlDown = false;
    }

    // Override to require Ctrl release between taps, so held-key auto-repeat doesn't trigger.
    public override bool Handle(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd, bool isKeyDown, bool isCharacterKey, IReadOnlySet<uint> pressedKeys)
    {
        bool isCtrlEvent = IsClearControl(mods, kbd);

        if (!isCtrlEvent)
        {
            if (HasUnexpectedPressedKeys(pressedKeys, ExpectedModifiers))
            {
                ResetState();
            }

            if (_isCtrlDown)
            {
                ResetState();
            }

            return false;
        }

        if (!isKeyDown)
        {
            _isCtrlDown = false;
            _lastTapReleasedAt = DateTime.UtcNow;
            _lastTapKeyCode = kbd.vkCode;
            return false;
        }

        if (HasUnexpectedPressedKeys(pressedKeys, ExpectedModifiers))
        {
            ResetState();
            return false;
        }

        // Ignore keyboard auto-repeat while key is still physically down.
        if (_isCtrlDown)
        {
            return false;
        }

        _isCtrlDown = true;

        if (CheckReadyToGo(mods, kbd))
        {
            _lastTapReleasedAt = DateTime.MinValue;
            _lastTapKeyCode = 0;
            action?.Invoke();
            return true;
        }

        return false;
    }
}

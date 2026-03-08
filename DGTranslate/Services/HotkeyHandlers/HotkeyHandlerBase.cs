using System;
using System.Collections.Generic;
using Core.Input;

namespace DGTranslate.Services.HotkeyHandlers;

public abstract class HotkeyHandlerBase
{
    protected Action? action;
    private bool _armed;
    private bool _mainKeyDown;
    private uint _armedKeyCode;
    private HotkeyModifiers _expectedModifiers;
    
    protected HotkeyHandlerBase(Action? action)
    {
        this.action = action;
    }

    public virtual int Priority => 0;

    protected bool IsGenerated(KBDLLHOOKSTRUCT kbd) => (kbd.flags & 0x10) != 0;
    protected abstract HotkeyModifiers ExpectedModifiers { get; }
    protected abstract bool CheckReadyToGo(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd);
    protected abstract bool IsExpectedNonModifierKey(uint vkCode);

    protected static bool IsCtrlKey(uint vkCode) =>
        vkCode == KeyboardConstants.VK_LCONTROL ||
        vkCode == KeyboardConstants.VK_RCONTROL ||
        vkCode == KeyboardConstants.VK_CONTROL;

    protected static bool IsShiftKey(uint vkCode) =>
        vkCode == KeyboardConstants.VK_LSHIFT ||
        vkCode == KeyboardConstants.VK_RSHIFT ||
        vkCode == KeyboardConstants.VK_SHIFT;

    protected static bool IsAltKey(uint vkCode) =>
        vkCode == KeyboardConstants.VK_LMENU ||
        vkCode == KeyboardConstants.VK_RMENU ||
        vkCode == KeyboardConstants.VK_MENU;

    protected static bool IsWinKey(uint vkCode) =>
        vkCode == KeyboardConstants.VK_LWIN ||
        vkCode == KeyboardConstants.VK_RWIN;

    private static bool IsExpectedModifierKey(uint vkCode, HotkeyModifiers expectedModifiers)
    {
        if (expectedModifiers.HasFlag(HotkeyModifiers.Ctrl) && IsCtrlKey(vkCode)) return true;
        if (expectedModifiers.HasFlag(HotkeyModifiers.Shift) && IsShiftKey(vkCode)) return true;
        if (expectedModifiers.HasFlag(HotkeyModifiers.Alt) && IsAltKey(vkCode)) return true;
        if (expectedModifiers.HasFlag(HotkeyModifiers.Win) && IsWinKey(vkCode)) return true;
        return false;
    }

    private bool IsExpectedKey(uint vkCode, HotkeyModifiers expectedModifiers) =>
        IsExpectedNonModifierKey(vkCode) || IsExpectedModifierKey(vkCode, expectedModifiers);

    private bool IsExpectedKey(uint vkCode) => IsExpectedKey(vkCode, _expectedModifiers);

    private bool AreExpectedModifiersDown(HotkeyModifiers mods) => (mods & _expectedModifiers) != 0;

    protected bool HasUnexpectedPressedKeys(IReadOnlySet<uint> pressedKeys, HotkeyModifiers expectedModifiers)
    {
        foreach (var key in pressedKeys)
        {
            if (!IsExpectedKey(key, expectedModifiers))
                return true;
        }
        return false;
    }

    private void Reset()
    {
        _armed = false;
        _mainKeyDown = false;
        _armedKeyCode = 0;
        _expectedModifiers = HotkeyModifiers.None;
    }

    public virtual bool Handle(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd, bool isKeyDown, bool isCharacterKey, IReadOnlySet<uint> pressedKeys)
    {
        if (IsGenerated(kbd)) return false;

        if (isKeyDown)
        {
            if (_armed)
            {
                if (!IsExpectedKey(kbd.vkCode))
                {
                    Reset();
                    return false;
                }
                return true;
            }

            if (!CheckReadyToGo(mods, kbd)) return false;
            var expectedModifiers = ExpectedModifiers;
            if (HasUnexpectedPressedKeys(pressedKeys, expectedModifiers)) return false;

            _armed = true;
            _mainKeyDown = true;
            _armedKeyCode = kbd.vkCode;
            _expectedModifiers = expectedModifiers;
            return true;
        }

        if (!_armed) return false;
        if (!IsExpectedKey(kbd.vkCode)) return false;

        if (kbd.vkCode == _armedKeyCode)
            _mainKeyDown = false;

        if (!_mainKeyDown && !AreExpectedModifiersDown(mods))
        {
            Reset();
            action?.Invoke();
            return true;
        }

        return true;
    }
}

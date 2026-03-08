using System;
using Core.Input;

namespace DGTranslate.Services.HotkeyHandlers;

public class HotkeyHandlerSimple: HotkeyHandlerBase
{
    private readonly Hotkey _hotkey;
    public HotkeyHandlerSimple(Hotkey hotkey, Action? action) : base(action)
    {
        _hotkey = hotkey;
    }

    protected override HotkeyModifiers ExpectedModifiers => _hotkey.Modifiers;

    protected override bool CheckReadyToGo(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd) => 
        _hotkey.KeyCode == kbd.vkCode && 
        _hotkey.Modifiers == mods && !IsGenerated(kbd);

    protected override bool IsExpectedNonModifierKey(uint vkCode) => _hotkey.KeyCode == vkCode;
}

using System;
using Core.Input;

namespace DGTranslate.Services.HotkeyHandlers;

public class HotkeyHandlerBreak: HotkeyHandlerBase
{
    public HotkeyHandlerBreak(Action? action) : base(action) { }

    protected override HotkeyModifiers ExpectedModifiers => HotkeyModifiers.None;

    protected override bool CheckReadyToGo(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd) 
        => kbd.vkCode == KeyboardConstants.VK_PAUSE && mods == HotkeyModifiers.None && !IsGenerated(kbd);

    protected override bool IsExpectedNonModifierKey(uint vkCode) => vkCode == KeyboardConstants.VK_PAUSE;
}

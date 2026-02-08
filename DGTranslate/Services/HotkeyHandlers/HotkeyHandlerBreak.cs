using System;
using Core.Input;

namespace DGTranslate.Services.HotkeyHandlers;

public class HotkeyHandlerBreak: HotkeyHandlerBase
{
    public HotkeyHandlerBreak(HotkeyModifiers mods, Action? action, KBDLLHOOKSTRUCT kbd) : 
        base(mods, action, kbd) { }

    protected override bool ReadyToGo => kbd.vkCode == KeyboardConstants.VK_PAUSE && mods == HotkeyModifiers.None && !IsGenerated;
}
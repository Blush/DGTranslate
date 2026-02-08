using System;
using Core.Input;

namespace DGTranslate.Services.HotkeyHandlers;

public class HotkeyHandlerSimple: HotkeyHandlerBase
{
    private readonly Hotkey _hotkey;
    public HotkeyHandlerSimple(HotkeyModifiers mods, Hotkey hotkey, Action? action, KBDLLHOOKSTRUCT kbd) : 
        base(mods, action, kbd)
    {
        _hotkey = hotkey;
        
        Console.WriteLine($"HotkeyHandlerSimple ({_hotkey}) is ready {ReadyToGo} when {kbd.vkCode} with {mods}");
    }

    protected override bool ReadyToGo => 
        _hotkey.KeyCode == kbd.vkCode && 
        _hotkey.Modifiers == mods && !IsGenerated;
}
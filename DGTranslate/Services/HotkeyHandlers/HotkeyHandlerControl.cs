using System;
using Core.Input;

namespace DGTranslate.Services.HotkeyHandlers;

public class HotkeyHandlerControl: HotkeyHandlerBase
{
    public HotkeyHandlerControl(Action? action) : base(action) { }

    protected override HotkeyModifiers ExpectedModifiers => HotkeyModifiers.None;

    protected override bool CheckReadyToGo(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd)
    {
        if (IsGenerated(kbd)) return false;
        int vkCode = (int)kbd.vkCode;
        bool isLCtrl = vkCode == KeyboardConstants.VK_LCONTROL;
        bool isRCtrl = vkCode == KeyboardConstants.VK_RCONTROL;
        return isLCtrl || isRCtrl || vkCode == KeyboardConstants.VK_CONTROL;
    }

    protected override bool IsExpectedNonModifierKey(uint vkCode) => IsCtrlKey(vkCode);
}

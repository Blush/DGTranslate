using System;
using Core.Input;

namespace DGTranslate.Services.HotkeyHandlers;

public class HotkeyHandlerControl: HotkeyHandlerBase
{
    private readonly bool _isCtrl;
    public HotkeyHandlerControl(HotkeyModifiers mods, Action? action, KBDLLHOOKSTRUCT kbd) : base(mods, action, kbd)
    {
        int vkCode = (int)kbd.vkCode;
        bool isLCtrl = vkCode == KeyboardConstants.VK_LCONTROL;
        bool isRCtrl = vkCode == KeyboardConstants.VK_RCONTROL;
        _isCtrl = isLCtrl || isRCtrl || vkCode == KeyboardConstants.VK_CONTROL;
    }

    protected override bool ReadyToGo => _isCtrl;
}
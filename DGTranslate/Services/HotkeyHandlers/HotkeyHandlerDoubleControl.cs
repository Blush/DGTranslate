using System;
using Core;
using Core.Input;
using Microsoft.Extensions.Options;

namespace DGTranslate.Services.HotkeyHandlers;

public class HotkeyHandlerDoubleControl: HotkeyHandlerBase
{
    private const int MIN_DOUBLE_DIFF = 50;
    private static DateTime _lastCtrlPress = DateTime.MinValue;
    private readonly bool _isDouble;

    public HotkeyHandlerDoubleControl(KeyboardOptions options, HotkeyModifiers mods, Action? action, KBDLLHOOKSTRUCT kbd) : base(mods, action, kbd)
    {
        int vkCode = (int)kbd.vkCode;
        bool isLCtrl = vkCode == KeyboardConstants.VK_LCONTROL;
        bool isRCtrl = vkCode == KeyboardConstants.VK_RCONTROL;
        bool isCtrl = isLCtrl || isRCtrl || vkCode == KeyboardConstants.VK_CONTROL;
        var diff = (DateTime.UtcNow - _lastCtrlPress).TotalMilliseconds;  
        if (isCtrl)
        {
            if (diff > MIN_DOUBLE_DIFF && diff<options.DoubleCtrlDelayMs)
            {
                _isDouble = true;
            }
            else
            {
                _lastCtrlPress = DateTime.UtcNow;
            }
        }
    }

    protected override bool ReadyToGo => _isDouble;
}
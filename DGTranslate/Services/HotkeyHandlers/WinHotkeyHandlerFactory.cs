using System;
using Core;
using Core.Input;
using Avalonia.Threading;

namespace DGTranslate.Services.HotkeyHandlers;

public sealed class WinHotkeyHandlerFactory : IHotkeyHandlerFactory
{
    private readonly KeyboardOptions _options;

    public WinHotkeyHandlerFactory(KeyboardOptions options)
    {
        _options = options;
    }

    public HotkeyHandlerBase? Create(HotkeyTrigger trigger, Action callback)
    {
        return trigger.Kind switch
        {
            HotkeyTriggerKind.DoubleCtrl when _options.AllowQuickTranslate =>
                new HotkeyHandlerDoubleControl(_options, () => { Dispatcher.UIThread.Post(callback); }),
            HotkeyTriggerKind.Hotkey =>
                new HotkeyHandlerSimple(trigger.Hotkey, callback),
            _ => null
        };
    }
}

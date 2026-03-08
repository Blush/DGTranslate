using System;
using Core.Input;

namespace DGTranslate.Services.HotkeyHandlers;

public interface IHotkeyHandlerFactory
{
    HotkeyHandlerBase? Create(HotkeyTrigger trigger, Action callback);
}

using System;
using Core.Input;

namespace DGTranslate.Services.HotkeyHandlers;

public abstract class HotkeyHandlerBase
{
    protected Action? action;
    
    protected HotkeyHandlerBase(Action? action)
    {
        this.action = action;
    }

    public virtual int Priority => 0;

    protected bool IsGenerated (KBDLLHOOKSTRUCT kbd) =>  (kbd.flags & 0x10) != 0;
    protected abstract bool CheckReadyToGo(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd);

    public virtual bool Handle(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd)
    {
        if (!CheckReadyToGo(mods, kbd)) return false;
        action?.Invoke();
        return true;
    }
}

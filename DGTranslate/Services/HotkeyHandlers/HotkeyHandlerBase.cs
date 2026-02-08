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

    protected bool IsGenerated (KBDLLHOOKSTRUCT kbd) =>  (kbd.flags & 0x10) != 0;
    protected abstract bool ReadyToGo(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd);

    public virtual void Handle(HotkeyModifiers mods, KBDLLHOOKSTRUCT kbd)
    {
        if (!ReadyToGo(mods, kbd)) return;
        action?.Invoke();
    }
}
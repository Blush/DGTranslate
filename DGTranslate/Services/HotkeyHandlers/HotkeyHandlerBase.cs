using System;
using Core.Input;

namespace DGTranslate.Services.HotkeyHandlers;

public abstract class HotkeyHandlerBase
{
    protected HotkeyModifiers mods;
    protected KBDLLHOOKSTRUCT kbd;
    protected Action? action;
    
    protected HotkeyHandlerBase(HotkeyModifiers mods, Action? action, KBDLLHOOKSTRUCT kbd)
    {
        this.mods = mods;
        this.action = action;
        this.kbd = kbd;
    }

    protected bool IsGenerated =>  (kbd.flags & 0x10) != 0;
    protected abstract bool ReadyToGo { get; }

    public virtual void Handle()
    {
        if (!ReadyToGo) return;
        action?.Invoke();
    }
}
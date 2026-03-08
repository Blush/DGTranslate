using System.Collections.Generic;
using Core;
using Core.Input;

namespace DGTranslate.Services.HotkeyProviders;

public sealed class AppHotkeyProvider : IHotkeyProvider
{
    private readonly HotkeyActions _actions;

    public AppHotkeyProvider(HotkeyActions actions)
    {
        _actions = actions;
    }

    public IEnumerable<HotkeyRegistration> GetHotkeys()
    {
        yield return new HotkeyRegistration(
            HotkeyTrigger.DoubleCtrl,
            () => _actions.Capture?.Invoke());

        yield return new HotkeyRegistration(
            HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.None, KeyboardConstants.VK_PAUSE)),
            () => _actions.ConvertLastWord?.Invoke());

        yield return new HotkeyRegistration(
            HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.Shift, KeyboardConstants.VK_PAUSE)),
            () => _actions.ConvertSelection?.Invoke());
    }
}

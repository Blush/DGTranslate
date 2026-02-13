using System.Collections.Generic;
using Core;
using Core.Input;
using DGTranslate.Services;

namespace DGTranslate.Services.HotkeyProviders;

public sealed class KeyboardOptionsHotkeyProvider : IHotkeyProvider
{
    private readonly KeyboardOptions _options;
    private readonly IFocusService _focusService;

    public KeyboardOptionsHotkeyProvider(KeyboardOptions options, IFocusService focusService)
    {
        _options = options;
        _focusService = focusService;
    }

    public IEnumerable<HotkeyRegistration> GetHotkeys()
    {
        if (!_options.AllowSwitchLanguage)
            yield break;

        switch (_options.SwitchLanguageScheme)
        {
            case SwitchLanguageScheme.DualControl:
                yield return new HotkeyRegistration(
                    HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.None, KeyboardConstants.VK_LCONTROL)),
                    () => _focusService.SwitchLanguage(_options.LeftKeyLanguage));
                yield return new HotkeyRegistration(
                    HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.None, KeyboardConstants.VK_RCONTROL)),
                    () => _focusService.SwitchLanguage(_options.RightKeyLanguage));
                break;

            case SwitchLanguageScheme.DualControlShift:
                yield return new HotkeyRegistration(
                    HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.Shift, KeyboardConstants.VK_LCONTROL)),
                    () => _focusService.SwitchLanguage(_options.LeftKeyLanguage));
                yield return new HotkeyRegistration(
                    HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.Shift, KeyboardConstants.VK_RCONTROL)),
                    () => _focusService.SwitchLanguage(_options.RightKeyLanguage));
                yield return new HotkeyRegistration(
                    HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.Ctrl, KeyboardConstants.VK_LSHIFT)),
                    () => _focusService.SwitchLanguage(_options.LeftKeyLanguage));
                yield return new HotkeyRegistration(
                    HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.Ctrl, KeyboardConstants.VK_RSHIFT)),
                    () => _focusService.SwitchLanguage(_options.RightKeyLanguage));
                break;
        }
    }
}

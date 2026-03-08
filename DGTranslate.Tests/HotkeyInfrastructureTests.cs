using System.Linq;
using Core;
using Core.Input;
using DGTranslate.Services;
using DGTranslate.Services.HotkeyHandlers;
using DGTranslate.Services.HotkeyProviders;
using Moq;
using NUnit.Framework;

namespace DGTranslate.Tests;

[TestFixture]
public class HotkeyInfrastructureTests
{
    [Test]
    public void WinHotkeyHandlerFactory_DoubleCtrl_RespectsAllowQuickTranslate()
    {
        var enabledOptions = new KeyboardOptions { AllowQuickTranslate = true };
        var enabledFactory = new WinHotkeyHandlerFactory(enabledOptions);
        var enabledHandler = enabledFactory.Create(HotkeyTrigger.DoubleCtrl, () => { });
        Assert.That(enabledHandler, Is.TypeOf<HotkeyHandlerDoubleControl>());

        var disabledOptions = new KeyboardOptions { AllowQuickTranslate = false };
        var disabledFactory = new WinHotkeyHandlerFactory(disabledOptions);
        var disabledHandler = disabledFactory.Create(HotkeyTrigger.DoubleCtrl, () => { });
        Assert.That(disabledHandler, Is.Null);
    }

    [Test]
    public void KeyboardOptionsHotkeyProvider_DualControlShift_CreatesFourHotkeys()
    {
        var options = new KeyboardOptions
        {
            AllowSwitchLanguage = true,
            SwitchLanguageScheme = SwitchLanguageScheme.DualControlShift
        };
        var focus = new Mock<IFocusService>(MockBehavior.Strict);
        var provider = new KeyboardOptionsHotkeyProvider(options, focus.Object);

        var hotkeys = provider.GetHotkeys().Select(h => h.Trigger).ToList();

        Assert.That(hotkeys.Count, Is.EqualTo(4));
        Assert.That(hotkeys, Does.Contain(HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.Shift, KeyboardConstants.VK_LCONTROL))));
        Assert.That(hotkeys, Does.Contain(HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.Shift, KeyboardConstants.VK_RCONTROL))));
        Assert.That(hotkeys, Does.Contain(HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.Ctrl, KeyboardConstants.VK_LSHIFT))));
        Assert.That(hotkeys, Does.Contain(HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.Ctrl, KeyboardConstants.VK_RSHIFT))));
    }
}

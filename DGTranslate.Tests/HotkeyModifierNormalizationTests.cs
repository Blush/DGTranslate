using Core;
using Core.Input;
using DGTranslate.Services;
using NUnit.Framework;

namespace DGTranslate.Tests;

[TestFixture]
public class HotkeyModifierNormalizationTests
{
    [Test]
    public void NormalizeModifiersForEvent_CtrlDown_RemovesCtrlFromMods()
    {
        var mods = HotkeyModifiers.Ctrl | HotkeyModifiers.Shift;
        var normalized = WinKeyboardHookService.NormalizeModifiersForEvent(
            mods, KeyboardConstants.VK_LCONTROL, isKeyDown: true);

        Assert.That(normalized, Is.EqualTo(HotkeyModifiers.Shift));
    }

    [Test]
    public void NormalizeModifiersForEvent_ShiftDown_RemovesShiftFromMods()
    {
        var mods = HotkeyModifiers.Ctrl | HotkeyModifiers.Shift;
        var normalized = WinKeyboardHookService.NormalizeModifiersForEvent(
            mods, KeyboardConstants.VK_LSHIFT, isKeyDown: true);

        Assert.That(normalized, Is.EqualTo(HotkeyModifiers.Ctrl));
    }

    [Test]
    public void NormalizeModifiersForEvent_NonModifier_DoesNotChangeMods()
    {
        var mods = HotkeyModifiers.Ctrl | HotkeyModifiers.Shift;
        var normalized = WinKeyboardHookService.NormalizeModifiersForEvent(
            mods, 0x41, isKeyDown: true);

        Assert.That(normalized, Is.EqualTo(mods));
    }
}

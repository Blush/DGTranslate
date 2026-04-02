using System.Collections.Generic;
using System.Threading;
using Core;
using Core.Input;
using DGTranslate.Services;
using DGTranslate.Services.HotkeyHandlers;
using NUnit.Framework;

namespace DGTranslate.Tests;

[TestFixture]
public class HotkeyHandlerBehaviorTests
{
    private static KBDLLHOOKSTRUCT Kbd(uint vkCode, uint flags = 0)
        => new() { vkCode = vkCode, flags = flags };

    [Test]
    public void HotkeyHandlerSimple_FiresOnRelease_AfterAllExpectedReleased()
    {
        var fired = 0;
        var handler = new HotkeyHandlerSimple(
            new Hotkey(HotkeyModifiers.Shift, KeyboardConstants.VK_LCONTROL),
            () => fired++);

        var pressedKeys = new HashSet<uint> { KeyboardConstants.VK_LSHIFT, KeyboardConstants.VK_LCONTROL };

        var armed = handler.Handle(HotkeyModifiers.Shift, Kbd(KeyboardConstants.VK_LCONTROL), true, false, pressedKeys);
        Assert.That(armed, Is.True);
        Assert.That(fired, Is.EqualTo(0));

        var ctrlUp = handler.Handle(HotkeyModifiers.Shift, Kbd(KeyboardConstants.VK_LCONTROL), false, false, new HashSet<uint>());
        Assert.That(ctrlUp, Is.True);
        Assert.That(fired, Is.EqualTo(0));

        var shiftUp = handler.Handle(HotkeyModifiers.None, Kbd(KeyboardConstants.VK_LSHIFT), false, false, new HashSet<uint>());
        Assert.That(shiftUp, Is.True);
        Assert.That(fired, Is.EqualTo(1));
    }

    [Test]
    public void HotkeyHandlerSimple_CancelsOnUnexpectedKey()
    {
        var fired = 0;
        var handler = new HotkeyHandlerSimple(
            new Hotkey(HotkeyModifiers.Shift, KeyboardConstants.VK_LCONTROL),
            () => fired++);

        var pressedKeys = new HashSet<uint> { KeyboardConstants.VK_LSHIFT, KeyboardConstants.VK_LCONTROL };

        var armed = handler.Handle(HotkeyModifiers.Shift, Kbd(KeyboardConstants.VK_LCONTROL), true, false, pressedKeys);
        Assert.That(armed, Is.True);

        var unexpected = handler.Handle(HotkeyModifiers.Shift, Kbd(0x41), true, true, pressedKeys); // 'A'
        Assert.That(unexpected, Is.False);

        handler.Handle(HotkeyModifiers.None, Kbd(KeyboardConstants.VK_LSHIFT), false, false, new HashSet<uint>());
        Assert.That(fired, Is.EqualTo(0));
    }

    [Test]
    public void HotkeyHandlerSimple_DoesNotArm_WhenOtherNonCharacterKeyIsPressed()
    {
        var fired = 0;
        var handler = new HotkeyHandlerSimple(
            new Hotkey(HotkeyModifiers.Shift, KeyboardConstants.VK_LCONTROL),
            () => fired++);

        var pressedKeys = new HashSet<uint>
        {
            KeyboardConstants.VK_LSHIFT,
            KeyboardConstants.VK_LCONTROL,
            KeyboardConstants.VK_LMENU
        };

        var armed = handler.Handle(HotkeyModifiers.Shift, Kbd(KeyboardConstants.VK_LCONTROL), true, false, pressedKeys);
        Assert.That(armed, Is.False);
        Assert.That(fired, Is.EqualTo(0));
    }

    [Test]
    public void HotkeyHandlerDoubleControl_FiresOnSecondPressWithinDelay()
    {
        var fired = 0;
        var options = new KeyboardOptions { DoubleCtrlDelayMs = 500 };
        var handler = new HotkeyHandlerDoubleControl(options, () => fired++);

        var pressed = new HashSet<uint> { KeyboardConstants.VK_LCONTROL };
        handler.Handle(HotkeyModifiers.None, Kbd(KeyboardConstants.VK_LCONTROL), true, false, pressed);
        handler.Handle(HotkeyModifiers.None, Kbd(KeyboardConstants.VK_LCONTROL), false, false, new HashSet<uint>());

        Thread.Sleep(60);

        handler.Handle(HotkeyModifiers.None, Kbd(KeyboardConstants.VK_LCONTROL), true, false, pressed);
        Assert.That(fired, Is.EqualTo(1));
    }

    [Test]
    public void HotkeyHandlerDoubleControl_DoesNotFire_WhenOtherKeyPressedBetween()
    {
        var fired = 0;
        var options = new KeyboardOptions { DoubleCtrlDelayMs = 500 };
        var handler = new HotkeyHandlerDoubleControl(options, () => fired++);

        handler.Handle(HotkeyModifiers.None, Kbd(KeyboardConstants.VK_LCONTROL), true, false,
            new HashSet<uint> { KeyboardConstants.VK_LCONTROL });

        Thread.Sleep(60);

        handler.Handle(HotkeyModifiers.Shift, Kbd(KeyboardConstants.VK_LSHIFT), true, false,
            new HashSet<uint> { KeyboardConstants.VK_LSHIFT });

        handler.Handle(HotkeyModifiers.None, Kbd(KeyboardConstants.VK_LCONTROL), true, false,
            new HashSet<uint> { KeyboardConstants.VK_LCONTROL });

        Assert.That(fired, Is.EqualTo(0));
    }

    [Test]
    public void HotkeyHandlerDoubleControl_DoesNotFire_OnCtrlAutoRepeatWithoutRelease()
    {
        var fired = 0;
        var options = new KeyboardOptions { DoubleCtrlDelayMs = 500 };
        var handler = new HotkeyHandlerDoubleControl(options, () => fired++);

        var pressed = new HashSet<uint> { KeyboardConstants.VK_LCONTROL };

        handler.Handle(HotkeyModifiers.None, Kbd(KeyboardConstants.VK_LCONTROL), true, false, pressed);
        Thread.Sleep(70);

        // Simulate keyboard auto-repeat while Ctrl is still held down (no key-up in between).
        handler.Handle(HotkeyModifiers.None, Kbd(KeyboardConstants.VK_LCONTROL), true, false, pressed);

        Assert.That(fired, Is.EqualTo(0));
    }
}

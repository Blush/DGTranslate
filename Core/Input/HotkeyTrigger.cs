namespace Core.Input;

public enum HotkeyTriggerKind
{
    Hotkey = 0,
    DoubleCtrl = 1
}

public readonly record struct HotkeyTrigger(HotkeyTriggerKind Kind, Hotkey Hotkey)
{
    public static HotkeyTrigger FromHotkey(Hotkey hotkey) => new(HotkeyTriggerKind.Hotkey, hotkey);
    public static HotkeyTrigger DoubleCtrl => new(HotkeyTriggerKind.DoubleCtrl, default);
}

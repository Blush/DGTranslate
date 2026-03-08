namespace Core.Input;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Ctrl = 1,
    Shift = 2,
    Alt = 4,
    Win = 8
}

public readonly record struct Hotkey(HotkeyModifiers Modifiers, int KeyCode)
{
    public override string ToString() => $"{Modifiers}+{KeyCode}";
}

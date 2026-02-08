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
    // public static Hotkey Parse(string s) => /* опционально: парсер "Ctrl+Shift+T" */;
}

/*
В Windows-реализации IHotkeyService маппим на WinAPI:

// helper для WinAPI RegisterHotKey
internal static class WinHotkeyMap
{
    public static (uint fsModifiers, uint vk) ToWinApi(this Hotkey hk)
    {
        uint mod = 0;
        if (hk.Modifiers.HasFlag(HotkeyModifiers.Alt))   mod |= 0x0001; // MOD_ALT
        if (hk.Modifiers.HasFlag(HotkeyModifiers.Ctrl))  mod |= 0x0002; // MOD_CONTROL
        if (hk.Modifiers.HasFlag(HotkeyModifiers.Shift)) mod |= 0x0004; // MOD_SHIFT
        if (hk.Modifiers.HasFlag(HotkeyModifiers.Win))   mod |= 0x0008; // MOD_WIN
        return (mod, (uint)hk.Key);
    }
}
*/
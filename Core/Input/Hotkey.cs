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

// Берём значения, совпадающие с Windows VK (удобно маппить на WinAPI).
public enum KeyCode : ushort
{
    A = 0x41, B = 0x42, Z = 0x5A,
    D0 = 0x30, D1 = 0x31, D9 = 0x39,
    F1 = 0x70, F2 = 0x71, F24 = 0x87,
    Pause = 0x13, // VK_PAUSE он же Break
    // Добавите по мере надобности: Tab=0x09, Escape=0x1B, etc.
}

public readonly record struct Hotkey(HotkeyModifiers Modifiers, KeyCode Key)
{
    public override string ToString() => $"{Modifiers}+{Key}";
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
using System;

namespace DGTranslate.Services;

public sealed class HotkeyActions
{
    public Action? Capture { get; set; }
    public Action? ConvertLastWord { get; set; }
    public Action? ConvertSelection { get; set; }
}

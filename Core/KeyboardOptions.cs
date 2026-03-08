namespace Core;

public class KeyboardOptions
{
    public SwitchLanguageScheme SwitchLanguageScheme { get; set; } = SwitchLanguageScheme.DualControl;
    public bool AllowQuickTranslate { get; set; } = true;
    public bool AllowSwitchLanguage { get; set; } = true;
    public string LeftKeyLanguage { get; set; } = "00000409"; // English (United States)
    public string RightKeyLanguage { get; set; } = "00000419"; // Russian
    public int DoubleCtrlDelayMs { get; set; } = 500;
}

public enum SwitchLanguageScheme
{
    DualControl = 0,
    DualControlShift = 1,
    // DualAlt = 2,
    
}

namespace Core;

public class KeyboardOptions
{
    public bool AllowSwitchLanguage { get; set; } = true;
    public string LeftCtrlLanguage { get; set; } = "00000409"; // English (United States)
    public string RightCtrlLanguage { get; set; } = "00000419"; // Russian
    public int DoubleCtrlDelayMs { get; set; } = 500;
}

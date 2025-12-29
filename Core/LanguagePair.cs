namespace Core;

public record LanguagePair(string Source, string Target)
{
    public string DisplayName => $"{(string.IsNullOrEmpty(Source) ? "auto" : Source)} - {Target}";
    
    public override string ToString() => DisplayName;
}

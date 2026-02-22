using Core;
using DGTranslate.Resources;

namespace DGTranslate.Models;

public record LanguageItem(string Code, string Name)
{
    public string DisplayName => string.IsNullOrEmpty(Code) ? Name : $"{Code} - {Name}";
    public override string ToString() => DisplayName;
}

public record LangPairItem(LanguagePair? Pair)
{
    public override string ToString() => Pair != null
        ? (string.IsNullOrEmpty(Pair.Source) ? AppResources.GetString("Lang_Auto", "auto") : Pair.Source) + " - " + Pair.Target
        : "";
}

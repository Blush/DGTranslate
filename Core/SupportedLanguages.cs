using System.Collections.Generic;

namespace Core;

public static class SupportedLanguages
{
    public static readonly IReadOnlyDictionary<string, string> Languages = new Dictionary<string, string>
    {
        { "AR", "Lang_AR" },
        { "BG", "Lang_BG" },
        { "CS", "Lang_CS" },
        { "DA", "Lang_DA" },
        { "DE", "Lang_DE" },
        { "EL", "Lang_EL" },
        { "EN-GB", "Lang_EN-GB" },
        { "EN-US", "Lang_EN-US" },
        { "ES", "Lang_ES" },
        { "ES-419", "Lang_ES-419" },
        { "ET", "Lang_ET" },
        { "FI", "Lang_FI" },
        { "FR", "Lang_FR" },
        { "HE", "Lang_HE" },
        { "HU", "Lang_HU" },
        { "ID", "Lang_ID" },
        { "IT", "Lang_IT" },
        { "JA", "Lang_JA" },
        { "KO", "Lang_KO" },
        { "LT", "Lang_LT" },
        { "LV", "Lang_LV" },
        { "NB", "Lang_NB" },
        { "NL", "Lang_NL" },
        { "PL", "Lang_PL" },
        { "PT-BR", "Lang_PT-BR" },
        { "PT-PT", "Lang_PT-PT" },
        { "RO", "Lang_RO" },
        { "RU", "Lang_RU" },
        { "SK", "Lang_SK" },
        { "SL", "Lang_SL" },
        { "SV", "Lang_SV" },
        { "TH", "Lang_TH" },
        { "TR", "Lang_TR" },
        { "UK", "Lang_UK" },
        { "VI", "Lang_VI" },
        { "ZH-HANS", "Lang_ZH-HANS" },
        { "ZH-HANT", "Lang_ZH-HANT" },
        { "SR", "Lang_SR" }
    };

    public static readonly string[] SourceLanguages = [ "auto", .. Languages.Keys ];
    public static readonly string[] TargetLanguages = [ .. Languages.Keys ];
}

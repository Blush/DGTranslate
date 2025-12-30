using System.Collections.Generic;

namespace Core;

public static class SupportedLanguages
{
    public static readonly IReadOnlyDictionary<string, string> Languages = new Dictionary<string, string>
    {
        { "BG", "Болгарский" },
        { "CS", "Чешский" },
        { "DA", "Датский" },
        { "DE", "Немецкий" },
        { "EL", "Греческий" },
        { "EN", "Английский (общий)" },
        { "EN-GB", "Английский (британский)" },
        { "EN-US", "Английский (американский)" },
        { "ES", "Испанский" },
        { "ET", "Эстонский" },
        { "FI", "Финский" },
        { "FR", "Французский" },
        { "HU", "Венгерский" },
        { "ID", "Индонезийский" },
        { "IT", "Итальянский" },
        { "JA", "Японский" },
        { "KO", "Корейский" },
        { "LT", "Литовский" },
        { "LV", "Латышский" },
        { "NB", "Норвежский (букмол)" },
        { "NL", "Нидерландский" },
        { "PL", "Польский" },
        { "PT", "Португальский (общий)" },
        { "PT-BR", "Португальский (Бразилия)" },
        { "PT-PT", "Португальский (Португалия)" },
        { "RO", "Румынский" },
        { "RU", "Русский" },
        { "SK", "Словацкий" },
        { "SL", "Словенский" },
        { "SV", "Шведский" },
        { "TR", "Турецкий" },
        { "UK", "Украинский" },
        { "ZH", "Китайский (общий)" },
        { "ZH-HANS", "Китайский (упрощённый)" },
        { "ZH-HANT", "Китайский (традиционный)" }
    };

    public static readonly string[] SourceLanguages = [ "auto", .. Languages.Keys ];
    public static readonly string[] TargetLanguages = [ .. Languages.Keys ];
}

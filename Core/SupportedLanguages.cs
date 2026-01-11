using System.Collections.Generic;

namespace Core;

public static class SupportedLanguages
{
    public static readonly IReadOnlyDictionary<string, string> Languages = new Dictionary<string, string>
    {
        { "AR", "Арабский" },
        { "BG", "Болгарский" },
        { "CS", "Чешский" },
        { "DA", "Датский" },
        { "DE", "Немецкий" },
        { "EL", "Греческий" },
        { "EN-GB", "Английский (британский)" },
        { "EN-US", "Английский (американский)" },
        { "ES", "Испанский" },
        { "ES-419", "Испанский (Латинская Америка)" },
        { "ET", "Эстонский" },
        { "FI", "Финский" },
        { "FR", "Французский" },
        { "HE", "Иврит" },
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
        { "PT-BR", "Португальский (Бразилия)" },
        { "PT-PT", "Португальский (Португалия)" },
        { "RO", "Румынский" },
        { "RU", "Русский" },
        { "SK", "Словацкий" },
        { "SL", "Словенский" },
        { "SV", "Шведский" },
        { "TH", "Тайский" },
        { "TR", "Турецкий" },
        { "UK", "Украинский" },
        { "VI", "Вьетнамский" },
        { "ZH-HANS", "Китайский (упрощённый)" },
        { "ZH-HANT", "Китайский (традиционный)" },
        { "SR", "Сербский" }
    };

    public static readonly string[] SourceLanguages = [ "auto", .. Languages.Keys ];
    public static readonly string[] TargetLanguages = [ .. Languages.Keys ];
}

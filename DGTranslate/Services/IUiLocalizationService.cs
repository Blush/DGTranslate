using System;

namespace DGTranslate.Services;

public interface IUiLocalizationService
{
    event Action<string> LanguageChanged;
    void ApplyLanguage(string? languageCode);
}

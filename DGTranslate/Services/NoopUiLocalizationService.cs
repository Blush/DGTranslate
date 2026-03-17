using System;

namespace DGTranslate.Services;

public sealed class NoopUiLocalizationService : IUiLocalizationService
{
    public event Action<string> LanguageChanged = delegate { };

    public void ApplyLanguage(string? languageCode)
    {
    }
}

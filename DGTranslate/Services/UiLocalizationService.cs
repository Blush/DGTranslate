using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using DGTranslate.Resources;

namespace DGTranslate.Services;

public sealed class UiLocalizationService : IUiLocalizationService
{
    private const string ResourcePrefix = "avares://DGTranslate/Resources/Strings.";
    private readonly IUiAlertService _alertService;
    private ResourceDictionary? _currentDictionary;

    public event Action<string> LanguageChanged = delegate { };

    public UiLocalizationService(IUiAlertService alertService)
    {
        _alertService = alertService;
    }

    public void ApplyLanguage(string? languageCode)
    {
        string lang = string.IsNullOrWhiteSpace(languageCode) ? "en" : languageCode.Trim().ToLowerInvariant();
        var app = Application.Current;
        if (app == null) return;

        var merged = app.Resources.MergedDictionaries;
        if (merged == null) return;

        var includesToRemove = merged.OfType<ResourceInclude>()
            .Where(r => r.Source != null && r.Source.ToString()?.StartsWith(ResourcePrefix, StringComparison.OrdinalIgnoreCase) == true)
            .ToList();
        foreach (var include in includesToRemove)
        {
            merged.Remove(include);
        }

        try
        {
            if (_currentDictionary != null)
                merged.Remove(_currentDictionary);

            var targetUri = new Uri($"{ResourcePrefix}{lang}.axaml");
            var loaded = (ResourceDictionary)AvaloniaXamlLoader.Load(targetUri);
            merged.Add(loaded);
            _currentDictionary = loaded;
            LanguageChanged(lang);
        }
        catch (Exception ex)
        {
            _alertService.ShowError(
                AppResources.GetString("Alert_LocalizationTitle", "Localization Error"),
                AppResources.GetString("Alert_LocalizationMessage", "Failed to load UI language."),
                ex.ToString(),
                ex);
            throw;
        }
    }
}

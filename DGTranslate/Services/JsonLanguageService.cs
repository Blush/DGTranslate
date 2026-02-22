using System;
using System.Collections.Generic;
using System.Linq;
using Core;
using DGTranslate.Resources;
using Microsoft.Extensions.Configuration;

namespace DGTranslate.Services;

public class JsonLanguageService : ILanguageService
{
    private readonly List<LanguagePair> _pairs = new();
    private LanguagePair _currentPair;
    private readonly IConfiguration _configuration;
    private readonly IAppSettingsStore _settingsStore;
    private readonly IUiAlertService _alertService;

    private sealed class LanguageSettings
    {
        public List<LanguagePair> Pairs { get; set; } = new();
    }

    public JsonLanguageService(IConfiguration configuration, IAppSettingsStore settingsStore, IUiAlertService alertService)
    {
        _configuration = configuration;
        _settingsStore = settingsStore;
        _alertService = alertService;
        Load();
        if (_pairs.Count == 0)
        {
            _pairs.Add(new LanguagePair("auto", "RU"));
            Save();
        }
        _currentPair = _pairs[0];
    }

    public IReadOnlyList<LanguagePair> GetPairs() => _pairs;

    public LanguagePair GetCurrentPair() => _currentPair;

    public void SetCurrentPair(LanguagePair pair)
    {
        _currentPair = pair;
    }

    public void AddPair(LanguagePair pair)
    {
        if (!_pairs.Any(p => p.Source == pair.Source && p.Target == pair.Target))
        {
            _pairs.Add(pair);
            Save();
        }
    }

    public void RemovePair(LanguagePair pair)
    {
        var existing = _pairs.FirstOrDefault(p => p.Source == pair.Source && p.Target == pair.Target);
        if (existing != null && _pairs.Count > 1) // Keep at least one
        {
            _pairs.Remove(existing);
            if (_currentPair == existing)
            {
                _currentPair = _pairs[0];
            }
            Save();
        }
    }

    private void Load()
    {
        try
        {
            var settings = _configuration.GetSection("Languages").Get<LanguageSettings>();
            if (settings?.Pairs != null && settings.Pairs.Count > 0)
            {
                _pairs.Clear();
                _pairs.AddRange(settings.Pairs);
                return;
            }

        }
        catch (Exception ex)
        {
            _alertService.ShowError(
                AppResources.GetString("Alert_SettingsReadTitle", "Settings Load Error"),
                AppResources.GetString("Alert_SettingsReadMessage", "Failed to load settings. Defaults will be used."),
                ex.ToString(),
                ex);
        }
    }

    private void Save()
    {
        try
        {
            var settings = new LanguageSettings { Pairs = new List<LanguagePair>(_pairs) };
            _settingsStore.UpdateSectionAsync("Languages", settings).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _alertService.ShowError(
                AppResources.GetString("Alert_SettingsWriteTitle", "Settings Save Error"),
                AppResources.GetString("Alert_SettingsWriteMessage", "Failed to save settings."),
                ex.ToString(),
                ex);
        }
    }

}

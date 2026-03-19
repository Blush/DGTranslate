using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Core;
using DGTranslate.Models;
using DGTranslate.Resources;
using DGTranslate.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Polly;

namespace DGTranslate.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private readonly ITranslator _translator;
    private readonly ILanguageService _languageService;
    private readonly IUiAlertService _alertService;
    private readonly IUiLocalizationService _uiLocalization;
    private readonly ILogger<MainViewModel> _logger;

    private string _originalText = string.Empty;
    private string _translatedText = string.Empty;
    private LanguageItem? _selectedLangFrom;
    private LanguageItem? _selectedLangTo;
    private LangPairItem? _selectedLangPair;
    private bool _isFavorite;
    private bool _isFavoriteEnabled;
    private List<LanguageItem> _languagesFrom = new();
    private List<LanguageItem> _languagesTo = new();
    private List<LangPairItem> _languagePairs = new();

    private CancellationTokenSource? _translateCts;
    private bool _translationTriggeredByText;
    private string? _lastDetectedSourceLanguage;
    private bool _isUpdating;
    private string _prevSource = "";
    private string _prevTarget = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    public MainViewModel(
        ITranslator translator,
        ILanguageService languageService,
        IUiAlertService alertService,
        IUiLocalizationService uiLocalization,
        ILogger<MainViewModel>? logger = null)
    {
        _translator = translator;
        _languageService = languageService;
        _alertService = alertService;
        _uiLocalization = uiLocalization;
        _logger = logger ?? NullLogger<MainViewModel>.Instance;
        _uiLocalization.LanguageChanged += OnUiLanguageChanged;
        Init();
    }

    public string OriginalText
    {
        get => _originalText;
        set
        {
            if (SetField(ref _originalText, value))
            {
                TriggerTranslation(fromTextChange: true);
            }
        }
    }

    public string TranslatedText
    {
        get => _translatedText;
        set => SetField(ref _translatedText, value);
    }

    public LanguageItem? SelectedLangFrom
    {
        get => _selectedLangFrom;
        set
        {
            if (_isUpdating)
            {
                SetField(ref _selectedLangFrom, value);
                return;
            }

            if (SetField(ref _selectedLangFrom, value))
            {
                OnLangFromChanged();
            }
        }
    }

    public LanguageItem? SelectedLangTo
    {
        get => _selectedLangTo;
        set
        {
            if (_isUpdating)
            {
                SetField(ref _selectedLangTo, value);
                return;
            }

            if (SetField(ref _selectedLangTo, value))
            {
                OnLangToChanged();
            }
        }
    }

    public LangPairItem? SelectedLangPair
    {
        get => _selectedLangPair;
        set
        {
            if (_isUpdating)
            {
                SetField(ref _selectedLangPair, value);
                return;
            }

            if (SetField(ref _selectedLangPair, value))
            {
                OnLangPairsChanged();
            }
        }
    }

    public bool IsFavorite
    {
        get => _isFavorite;
        set => SetField(ref _isFavorite, value);
    }

    public bool IsFavoriteEnabled
    {
        get => _isFavoriteEnabled;
        set => SetField(ref _isFavoriteEnabled, value);
    }

    public List<LanguageItem> LanguagesFrom
    {
        get => _languagesFrom;
        private set => SetField(ref _languagesFrom, value);
    }

    public List<LanguageItem> LanguagesTo
    {
        get => _languagesTo;
        private set => SetField(ref _languagesTo, value);
    }

    public List<LangPairItem> LanguagePairs
    {
        get => _languagePairs;
        private set => SetField(ref _languagePairs, value);
    }

    private void Init()
    {
        UpdateLanguageLists();
        
        _isUpdating = true;
        
        UpdateLangPairsList(null);
        var firstPair = _languagePairs.Skip(1).FirstOrDefault()?.Pair;
        
        if (firstPair != null)
        {
            UpdateLangPairsList(firstPair);
            SetLangFromTo(firstPair.Source, firstPair.Target);
            _prevSource = firstPair.Source;
            _prevTarget = firstPair.Target;
        }
        else
        {
            SetLangFromTo("", "RU");
            UpdateLangPairsList(new LanguagePair("", "RU"));
            _prevSource = "";
            _prevTarget = "RU";
        }
        _isUpdating = false;
        
        UpdateFavoriteButton();
    }

    public void UpdateLanguageLists()
    {
        var favoritePairs = _languageService.GetPairs();
        var sourceCode = SelectedLangFrom?.Code;
        var targetCode = SelectedLangTo?.Code;

        var allLanguages = SupportedLanguages.Languages
            .Select(kv => new LanguageItem(kv.Key, AppResources.GetString(kv.Value, kv.Key)))
            .OrderBy(l => l.Name)
            .ToList();

        var codesInPairs = favoritePairs.SelectMany(p => new[] { p.Source, p.Target }).ToHashSet();

        var sortedLanguages = allLanguages
            .OrderByDescending(l => codesInPairs.Contains(l.Code))
            .ThenBy(l => l.Name)
            .ToList();

        var fromLanguages = new List<LanguageItem> { new("", AppResources.GetString("Lang_Auto", "auto")) };
        fromLanguages.AddRange(sortedLanguages);

        var toLanguages = new List<LanguageItem> { new("", "") };
        toLanguages.AddRange(sortedLanguages);

        var oldUpdating = _isUpdating;
        _isUpdating = true;
        
        LanguagesFrom = fromLanguages;
        LanguagesTo = toLanguages;

        if (sourceCode != null || targetCode != null)
        {
            SetLangFromTo(sourceCode ?? "", targetCode ?? "");
        }

        _isUpdating = oldUpdating;
    }

    private void OnUiLanguageChanged(string _)
    {
        UpdateLanguageLists();
        UpdateLangPairsList(SelectedLangPair?.Pair);
    }

    private void UpdateLangPairsList(LanguagePair? currentPair)
    {
        var favorites = _languageService.GetPairs();
        var list = favorites.Select(p => new LangPairItem(p)).ToList();

        if (currentPair != null && !favorites.Any(f => f.Source == currentPair.Source && f.Target == currentPair.Target))
        {
            list.Add(new LangPairItem(currentPair));
        }

        list.Insert(0, new LangPairItem(null));
        LanguagePairs = list;
        
        if (currentPair != null)
        {
            SelectedLangPair = list.FirstOrDefault(i => i.Pair != null && i.Pair.Source == currentPair.Source && i.Pair.Target == currentPair.Target);
        }
        else
        {
            SelectedLangPair = list.FirstOrDefault();
        }
    }

    private void SetLangFromTo(string source, string target)
    {
        SelectedLangFrom = FindBestMatch(LanguagesFrom, source);
        SelectedLangTo = FindBestMatch(LanguagesTo, target);
    }

    private LanguageItem? FindBestMatch(IEnumerable<LanguageItem> items, string code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return items.FirstOrDefault(l => string.IsNullOrEmpty(l.Code));
        }

        var list = items.ToList();
        var exact = list.FirstOrDefault(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact;

        var prefixMatch = list.FirstOrDefault(l => l.Code.StartsWith(code + "-", StringComparison.OrdinalIgnoreCase));
        if (prefixMatch != null) return prefixMatch;

        if (code.Contains('-'))
        {
            var baseCode = code.Split('-')[0];
            var baseMatch = list.FirstOrDefault(l => l.Code.Equals(baseCode, StringComparison.OrdinalIgnoreCase));
            if (baseMatch != null) return baseMatch;
        }

        return null;
    }

    private void OnLangPairsChanged()
    {
        if (_isUpdating) return;

        _isUpdating = true;
        if (SelectedLangPair?.Pair != null)
        {
            SetLangFromTo(SelectedLangPair.Pair.Source, SelectedLangPair.Pair.Target);
        }
        else
        {
            SetLangFromTo("", "");
        }
        
        UpdateLangPairsList(SelectedLangPair?.Pair);
        _isUpdating = false;
        
        UpdateFavoriteButton();
        TriggerTranslation(fromTextChange: false);
    }

    public void SwapLanguages()
    {
        var source = SelectedLangFrom?.Code ?? "";
        var target = SelectedLangTo?.Code ?? "";
        var originalText = OriginalText;
        var translatedText = TranslatedText;

        // Decide what to swap with what.
        // If we came here from OnLangFromChanged, then 'source' is already new and '_prevSource' is old.
        // If from the button, then 'source' and '_prevSource' are the same (usually).
        
        string newSource;
        string newTarget;

        if (source == target && !string.IsNullOrEmpty(target))
        {
            // Duplicate case when changing one of the lists
            newSource = _prevTarget;
            newTarget = _prevSource;
        }
        else
        {
            // Normal swap via the button
            var effectiveSource = source;
            if (string.IsNullOrEmpty(source))
            {
                if (!string.IsNullOrEmpty(_lastDetectedSourceLanguage))
                {
                    effectiveSource = _lastDetectedSourceLanguage;
                }
                else
                {
                    return;
                }
            }
            newSource = target;
            newTarget = effectiveSource;
        }

        _isUpdating = true;
        SetLangFromTo(newSource, newTarget);
        _prevSource = newSource;
        _prevTarget = newTarget;
        _isUpdating = false;
        
        OriginalText = translatedText;
        TranslatedText = originalText;

        UpdateTranslationContext(newSource, newTarget);
    }

    private void OnLangFromChanged()
    {
        if (_isUpdating) return;

        var source = SelectedLangFrom?.Code ?? "";
        var target = SelectedLangTo?.Code ?? "";
        var effectiveSource = string.IsNullOrEmpty(source) ? (_lastDetectedSourceLanguage ?? "") : source;

        if (!string.IsNullOrEmpty(effectiveSource) && !string.IsNullOrEmpty(target) && effectiveSource == target)
        {
            SwapLanguages();
            return;
        }

        _prevSource = source;
        _prevTarget = target;
        UpdateTranslationContext(source, target);
    }

    private void OnLangToChanged()
    {
        if (_isUpdating) return;

        var source = SelectedLangFrom?.Code ?? "";
        var target = SelectedLangTo?.Code ?? "";
        var effectiveSource = string.IsNullOrEmpty(source) ? (_lastDetectedSourceLanguage ?? "") : source;

        if (!string.IsNullOrEmpty(effectiveSource) && !string.IsNullOrEmpty(target) && effectiveSource == target)
        {
            SwapLanguages();
            return;
        }

        _prevSource = source;
        _prevTarget = target;
        UpdateTranslationContext(source, target);
    }

    private void UpdateTranslationContext(string source, string target)
    {
        var currentPair = new LanguagePair(source, target);
        
        _isUpdating = true;
        UpdateLangPairsList(currentPair);
        _isUpdating = false;

        UpdateFavoriteButton();
        TriggerTranslation(fromTextChange: false);
    }

    private void UpdateFavoriteButton()
    {
        var target = SelectedLangTo?.Code ?? "";
        IsFavoriteEnabled = !string.IsNullOrEmpty(target);

        if (IsFavoriteEnabled)
        {
            var source = SelectedLangFrom?.Code ?? "";
            var favorites = _languageService.GetPairs();
            IsFavorite = favorites.Any(f => f.Source == source && f.Target == target);
        }
        else
        {
            IsFavorite = false;
        }
    }

    public void ToggleFavorite()
    {
        var source = SelectedLangFrom?.Code ?? "";
        var target = SelectedLangTo?.Code ?? "";
        if (string.IsNullOrEmpty(target)) return;

        var pair = new LanguagePair(source, target);

        if (IsFavorite)
        {
            _languageService.AddPair(pair);
        }
        else
        {
            _languageService.RemovePair(pair);
        }
        
        _isUpdating = true;
        UpdateLanguageLists();
        UpdateLangPairsList(pair);
        _isUpdating = false;
    }

    public void TriggerTranslation()
    {
        TriggerTranslation(fromTextChange: false);
    }

    private void TriggerTranslation(bool fromTextChange)
    {
        _translationTriggeredByText = fromTextChange;
        PerformTranslation();
    }

    private async void PerformTranslation()
    {
        _translateCts?.Cancel();
        _translateCts = new CancellationTokenSource();
        var ct = _translateCts.Token;

        try
        {
            if(_translationTriggeredByText)
            {
                // debounce if it is printings word by word
                await Task.Delay(300, ct);
            }

            var text = OriginalText;
            if (string.IsNullOrWhiteSpace(text))
            {
                TranslatedText = "";
                return;
            }

            var target = SelectedLangTo?.Code;
            if (string.IsNullOrEmpty(target))
            {
                return;
            }

            var source = SelectedLangFrom?.Code ?? "auto";
            
            var result = await ExecuteTranslationWithRetriesAsync(text, source, target, ct);

            if (!ct.IsCancellationRequested)
            {
                TranslatedText = result.Text;
                if (!string.IsNullOrEmpty(result.DetectedSourceLanguage))
                {
                    var matched = FindBestMatch(LanguagesTo, result.DetectedSourceLanguage);
                    _lastDetectedSourceLanguage = matched?.Code;
                }
            }

            if (_translationTriggeredByText && IsTranslationError(result.Text))
            {
                _alertService.ShowError(
                    AppResources.GetString("Alert_TranslationErrorTitle", "Translation Error"),
                    AppResources.GetString("Alert_TranslationErrorMessage", "Failed to translate the text."),
                    result.Text);
            }
        }
        catch (TaskCanceledException ex)
        {
            // Cancellation is expected for debounce/restart flows, but log unexpected cancel causes.
            if (!ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Translation task was canceled without cancellation request.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PerformTranslation failed.");
            TranslatedText = $"[Error: {ex.Message}]";
        }
    }

    private async Task<TranslationResult> ExecuteTranslationWithRetriesAsync(string text, string source, string target, CancellationToken ct)
    {
        const int maxRetries = 3;
        var retryPolicy = Policy<TranslationResult?>
            .Handle<Exception>(ex => ex is not OperationCanceledException)
            .OrResult(result => result is null)
            .WaitAndRetryAsync(
                retryCount: maxRetries,
                sleepDurationProvider: attempt => TimeSpan.FromMilliseconds(100 * attempt),
                onRetry: (outcome, _, attempt, _) =>
                {
                    if (outcome.Exception is not null)
                    {
                        _logger.LogWarning(
                            outcome.Exception,
                            "Translation attempt {Attempt} failed for source '{Source}' and target '{Target}'. Retrying...",
                            attempt,
                            source,
                            target);
                        return;
                    }

                    _logger.LogWarning(
                        "Translation attempt {Attempt} returned null for source '{Source}' and target '{Target}'. Retrying...",
                        attempt,
                        source,
                        target);
                });

        var result = await retryPolicy.ExecuteAsync(
            async cancellationToken => await _translator.TranslateAsync(text, source, target, cancellationToken),
            ct);

        return result ?? new TranslationResult("[Error: Failed to translate the text.]", null);
    }

    private static bool IsTranslationError(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        return text.StartsWith("[DeepL Error:", StringComparison.OrdinalIgnoreCase)
               || text.StartsWith("[Google Error:", StringComparison.OrdinalIgnoreCase)
               || text.StartsWith("[Error:", StringComparison.OrdinalIgnoreCase);
    }

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}


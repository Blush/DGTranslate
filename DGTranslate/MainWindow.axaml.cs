using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Core;
using Microsoft.Extensions.DependencyInjection;

namespace DGTranslate;

public partial class MainWindow : Window
{
    private CancellationTokenSource? _translateCts;
    private bool _isUpdatingCombos;
    private string? _lastDetectedSourceLanguage;
    private string _prevSource = "";
    private string _prevTarget = "";

    public MainWindow()
    {
        InitializeComponent();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Hide();
            if (e.Key == Key.F1) ShowHelp();
        };
        OriginalBox.KeyDown += OnOriginalBoxKeyDown;
        OriginalBox.TextChanged += OnOriginalBoxTextChanged;

        LangPairsCombo.SelectionChanged += OnLangPairsChanged;
        LangFromCombo.SelectionChanged += OnLangFromChanged;
        LangToCombo.SelectionChanged += OnLangToChanged;

        InitLanguageLists();
    }

    private void InitLanguageLists()
    {
        UpdateLanguageLists();

        // 2. Устанавливаем начальное значение
        _isUpdatingCombos = true;
        
        UpdateLangPairsList(null);
        var firstPair = (LangPairsCombo.ItemsSource as IEnumerable<LangPairItem>)?.Skip(1).FirstOrDefault()?.Pair;
        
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
        _isUpdatingCombos = false;
        
        UpdateFavoriteButton();
    }

    private void UpdateLanguageLists()
    {
        var sp = ((App)Application.Current!).Services;
        var langService = sp.GetRequiredService<ILanguageService>();
        var favoritePairs = langService.GetPairs();

        var sourceCode = (LangFromCombo.SelectedItem as LanguageItem)?.Code;
        var targetCode = (LangToCombo.SelectedItem as LanguageItem)?.Code;

        // 1. Заполняем LangFrom и LangTo
        var allLanguages = SupportedLanguages.Languages
            .Select(kv => new LanguageItem(kv.Key, kv.Value))
            .OrderBy(l => l.Name)
            .ToList();

        var codesInPairs = favoritePairs.SelectMany(p => new[] { p.Source, p.Target }).ToHashSet();

        var sortedLanguages = allLanguages
            .OrderByDescending(l => codesInPairs.Contains(l.Code))
            .ThenBy(l => l.Name)
            .ToList();

        var fromLanguages = new List<LanguageItem> { new("", "авто") };
        fromLanguages.AddRange(sortedLanguages);

        var toLanguages = new List<LanguageItem> { new("", "") };
        toLanguages.AddRange(sortedLanguages);

        var oldUpdating = _isUpdatingCombos;
        _isUpdatingCombos = true;
        
        LangFromCombo.ItemsSource = fromLanguages;
        LangToCombo.ItemsSource = toLanguages;

        if (sourceCode != null || targetCode != null)
        {
            SetLangFromTo(sourceCode ?? "", targetCode ?? "");
        }

        _isUpdatingCombos = oldUpdating;
    }

    private void UpdateLangPairsList(LanguagePair? currentPair)
    {
        var sp = ((App)Application.Current!).Services;
        var langService = sp.GetRequiredService<ILanguageService>();
        var favorites = langService.GetPairs();

        var list = favorites.Select(p => new LangPairItem(p)).ToList();

        if (currentPair != null && !favorites.Any(f => f.Source == currentPair.Source && f.Target == currentPair.Target))
        {
            list.Add(new LangPairItem(currentPair));
        }

        // Добавляем пустой элемент в начало (согласно ТЗ: У выпадающего списка есть элемент по умолчанию - пустой)
        list.Insert(0, new LangPairItem(null));

        LangPairsCombo.ItemsSource = list;
        
        if (currentPair != null)
        {
            LangPairsCombo.SelectedItem = list.FirstOrDefault(i => i.Pair != null && i.Pair.Source == currentPair.Source && i.Pair.Target == currentPair.Target);
        }
        else
        {
            LangPairsCombo.SelectedIndex = 0;
        }
    }

    private void SetLangFromTo(string source, string target)
    {
        var fromList = (IEnumerable<LanguageItem>)LangFromCombo.ItemsSource!;
        var toList = (IEnumerable<LanguageItem>)LangToCombo.ItemsSource!;

        LangFromCombo.SelectedItem = FindBestMatch(fromList, source);
        LangToCombo.SelectedItem = FindBestMatch(toList, target);
    }

    private LanguageItem? FindBestMatch(IEnumerable<LanguageItem> items, string code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return items.FirstOrDefault(l => string.IsNullOrEmpty(l.Code));
        }

        var list = items.ToList();

        // 1. Точное совпадение
        var exact = list.FirstOrDefault(l => l.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact;

        // 2. Поиск по префиксу (например, "EN" -> "EN-US")
        var prefixMatch = list.FirstOrDefault(l => l.Code.StartsWith(code + "-", StringComparison.OrdinalIgnoreCase));
        if (prefixMatch != null) return prefixMatch;

        // 3. Если ищем "EN-US", а есть только "EN" (на всякий случай, хотя в обратную сторону тоже полезно)
        if (code.Contains('-'))
        {
            var baseCode = code.Split('-')[0];
            var baseMatch = list.FirstOrDefault(l => l.Code.Equals(baseCode, StringComparison.OrdinalIgnoreCase));
            if (baseMatch != null) return baseMatch;
        }

        return null;
    }

    private void OnLangPairsChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingCombos) return;

        if (LangPairsCombo.SelectedItem is LangPairItem item)
        {
            _isUpdatingCombos = true;
            if (item.Pair != null)
            {
                SetLangFromTo(item.Pair.Source, item.Pair.Target);
                _prevSource = item.Pair.Source;
                _prevTarget = item.Pair.Target;
            }
            else
            {
                // Пустой элемент? В ТЗ сказано "У выпадающего списка есть элемент по умолчанию - пустой".
                // В случае если в LangPairsCombo выбран элемент по умолчанию, оба списка языков нужно тоже установить в состояние по умолчанию
                SetLangFromTo("", "");
                _prevSource = "";
                _prevTarget = "";
            }
            
            // Перестраиваем список пар, чтобы убрать временную пару, если она была выбрана ранее
            UpdateLangPairsList(item.Pair);
            _isUpdatingCombos = false;
            
            UpdateFavoriteButton();
            TriggerTranslation();
        }
    }

    private void OnLangFromChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingCombos) return;

        var source = (LangFromCombo.SelectedItem as LanguageItem)?.Code ?? "";
        var target = (LangToCombo.SelectedItem as LanguageItem)?.Code ?? "";

        if (!string.IsNullOrEmpty(source) && !string.IsNullOrEmpty(target) && source == target)
        {
            // Пользователь изменил Source на тот, что уже в Target.
            // Ставим в Target старый Source.
            var oldSource = _prevSource;
            
            // Своп текста при дублировании
            var originalText = OriginalBox.Text ?? "";
            var translatedText = TranslatedBox.Text ?? "";
            OriginalBox.Text = translatedText;
            TranslatedBox.Text = originalText;

            SetLangFromTo(source, oldSource);
            source = (LangFromCombo.SelectedItem as LanguageItem)?.Code ?? "";
            target = (LangToCombo.SelectedItem as LanguageItem)?.Code ?? "";
        }

        _prevSource = source;
        _prevTarget = target;
        UpdateTranslationContext(source, target);
    }

    private void OnLangToChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingCombos) return;

        var source = (LangFromCombo.SelectedItem as LanguageItem)?.Code ?? "";
        var target = (LangToCombo.SelectedItem as LanguageItem)?.Code ?? "";

        if (!string.IsNullOrEmpty(source) && !string.IsNullOrEmpty(target) && source == target)
        {
            // Пользователь изменил Target на тот, что уже в Source.
            // Ставим в Source старый Target.
            var oldTarget = _prevTarget;
            
            // Своп текста при дублировании
            var originalText = OriginalBox.Text ?? "";
            var translatedText = TranslatedBox.Text ?? "";
            OriginalBox.Text = translatedText;
            TranslatedBox.Text = originalText;

            SetLangFromTo(oldTarget, target);
            source = (LangFromCombo.SelectedItem as LanguageItem)?.Code ?? "";
            target = (LangToCombo.SelectedItem as LanguageItem)?.Code ?? "";
        }

        _prevSource = source;
        _prevTarget = target;
        UpdateTranslationContext(source, target);
    }

    private void UpdateTranslationContext(string source, string target)
    {
        var currentPair = new LanguagePair(source, target);
        
        _isUpdatingCombos = true;
        UpdateLangPairsList(currentPair);
        _isUpdatingCombos = false;

        UpdateFavoriteButton();
        TriggerTranslation();
    }

    private void UpdateFavoriteButton()
    {
        var target = (LangToCombo.SelectedItem as LanguageItem)?.Code ?? "";
        FavoriteToggle.IsEnabled = !string.IsNullOrEmpty(target);

        if (FavoriteToggle.IsEnabled)
        {
            var source = (LangFromCombo.SelectedItem as LanguageItem)?.Code ?? "";
            var sp = ((App)Application.Current!).Services;
            var langService = sp.GetRequiredService<ILanguageService>();
            var favorites = langService.GetPairs();
            
            FavoriteToggle.IsChecked = favorites.Any(f => f.Source == source && f.Target == target);
        }
        else
        {
            FavoriteToggle.IsChecked = false;
        }
    }

    private void OnFavoriteToggleClick(object? sender, RoutedEventArgs e)
    {
        var source = (LangFromCombo.SelectedItem as LanguageItem)?.Code ?? "";
        var target = (LangToCombo.SelectedItem as LanguageItem)?.Code ?? "";
        if (string.IsNullOrEmpty(target)) return;

        var pair = new LanguagePair(source, target);
        var sp = ((App)Application.Current!).Services;
        var langService = sp.GetRequiredService<ILanguageService>();

        if (FavoriteToggle.IsChecked == true)
        {
            langService.AddPair(pair);
        }
        else
        {
            langService.RemovePair(pair);
        }
        
        _isUpdatingCombos = true;
        UpdateLanguageLists(); // Обновляем сортировку в LangFrom/To
        UpdateLangPairsList(pair);
        _isUpdatingCombos = false;
    }

    private void OnSwapLanguagesClick(object? sender, RoutedEventArgs e)
    {
        var source = (LangFromCombo.SelectedItem as LanguageItem)?.Code ?? "";
        var target = (LangToCombo.SelectedItem as LanguageItem)?.Code ?? "";
        var originalText = OriginalBox.Text ?? "";
        var translatedText = TranslatedBox.Text ?? "";

        // Если источник пустой (auto), то при свопе целевой станет auto? 
        // В ТЗ сказано "изменить направление перевода". Обычно это swap.
        // Но auto нельзя поставить в Target в DeepL.
        if (string.IsNullOrEmpty(source))
        {
            // Если исходный был "авто" - искать в списке и устанавливать язык соответствующий определённому ранее.
            if (!string.IsNullOrEmpty(_lastDetectedSourceLanguage))
            {
                source = _lastDetectedSourceLanguage;
            }
            else
            {
                return; // Нечего свопать
            }
        }

        _isUpdatingCombos = true;
        SetLangFromTo(target, source);
        _prevSource = target;
        _prevTarget = source;
        _isUpdatingCombos = false;
        
        // Своп текста
        OriginalBox.Text = translatedText;
        TranslatedBox.Text = originalText;

        UpdateTranslationContext(target, source);
    }

    private void OnHelpClick(object? sender, RoutedEventArgs e)
    {
        ShowHelp();
    }

    private void OnTranslateClick(object? sender, RoutedEventArgs e)
    {
        TriggerTranslation();
    }

    private void ShowHelp()
    {
        var helpWindow = new HelpWindow();
        helpWindow.ShowDialog(this);
    }

    private void TriggerTranslation()
    {
        PerformTranslation();
    }

    public record LanguageItem(string Code, string Name)
    {
        public string DisplayName => string.IsNullOrEmpty(Code) ? Name : $"{Code} - {Name}";
        public override string ToString() => DisplayName;
    }

    public record LangPairItem(LanguagePair? Pair)
    {
        public override string ToString() => Pair != null ? (string.IsNullOrEmpty(Pair.Source) ? "авто" : Pair.Source) + " - " + Pair.Target : "";
    }

    public void SetOriginalText(string text)
    {
        OriginalBox.Text = text;
        TriggerTranslation();
    }

    private void OnOriginalBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Tab or Key.Space)
        {
            TriggerTranslation();
        }
    }

    private void OnOriginalBoxTextChanged(object? sender, TextChangedEventArgs e)
    {
        var text = OriginalBox.Text;
        if (!string.IsNullOrEmpty(text) && text.EndsWith('.'))
        {
            TriggerTranslation();
        }
    }

    private async void PerformTranslation()
    {
        _translateCts?.Cancel();
        _translateCts = new CancellationTokenSource();
        var ct = _translateCts.Token;

        try
        {
            // Debounce 300ms
            await Task.Delay(300, ct);

            var text = OriginalBox.Text;
            if (string.IsNullOrWhiteSpace(text))
            {
                TranslatedBox.Text = "";
                return;
            }

            var target = (LangToCombo.SelectedItem as LanguageItem)?.Code;
            if (string.IsNullOrEmpty(target))
            {
                return;
            }

            var source = (LangFromCombo.SelectedItem as LanguageItem)?.Code ?? "auto";

            var sp = ((App)Application.Current!).Services;
            var translator = sp.GetRequiredService<ITranslator>();
            
            var result = await translator.TranslateAsync(text, source, target, ct);
            
            if (!ct.IsCancellationRequested)
            {
                TranslatedBox.Text = result.Text;
                if (!string.IsNullOrEmpty(result.DetectedSourceLanguage))
                {
                    _lastDetectedSourceLanguage = result.DetectedSourceLanguage;
                }
            }
        }
        catch (TaskCanceledException)
        {
            // Ignore
        }
        catch (Exception ex)
        {
            TranslatedBox.Text = $"[Error: {ex.Message}]";
        }
    }
}

// Небольшой helper для доступа к DI из окна:
static class AppServicesExtensions
{
    public static IServiceProvider Services(this Application app)
        => ((App)app).GetServices();
    public static IServiceProvider GetServices(this App app)
        => app.Services;
}

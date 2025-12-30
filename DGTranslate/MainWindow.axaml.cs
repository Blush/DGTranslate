using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Core;
using Microsoft.Extensions.DependencyInjection;

namespace DGTranslate;

public partial class MainWindow : Window
{
    private CancellationTokenSource? _translateCts;
    private List<LanguageDisplayItem> _allItems = new();

    public MainWindow()
    {
        InitializeComponent();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Hide(); };
        OriginalBox.TextChanged += OnOriginalTextChanged;
        LanguageSearchBox.TextChanged += OnLanguageSearchChanged;

        // Инициализация селектора языков
        RefreshLanguageList();
    }

    private void RefreshLanguageList()
    {
        var sp = ((App)Application.Current!).Services;
        var langService = sp.GetRequiredService<ILanguageService>();
        
        var currentPairs = langService.GetPairs();
        var selected = langService.GetCurrentPair();

        _allItems = currentPairs.Select(p => new LanguageDisplayItem(p, false)).ToList();
        
        LanguageSelector.ItemsSource = _allItems;
        LanguageSelector.SelectedItem = _allItems.FirstOrDefault(i => i.Pair.Source == selected.Source && i.Pair.Target == selected.Target);

        LanguageSelector.SelectionChanged -= OnLanguageSelectionChanged;
        LanguageSelector.SelectionChanged += OnLanguageSelectionChanged;
    }

    private void OnLanguageSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (LanguageSelector.SelectedItem is LanguageDisplayItem item)
        {
            var sp = ((App)Application.Current!).Services;
            var langService = sp.GetRequiredService<ILanguageService>();
            
            if (item.IsNew)
            {
                langService.AddPair(item.Pair);
                LanguageSearchBox.Text = ""; // Clear filter
                RefreshLanguageList();
            }
            else
            {
                langService.SetCurrentPair(item.Pair);
                // Принудительно запускаем перевод при смене языка
                OnOriginalTextChanged(null, null!);
            }
        }
    }

    private void OnLanguageSearchChanged(object? sender, TextChangedEventArgs e)
    {
        var filter = LanguageSearchBox.Text?.Trim();
        if (string.IsNullOrEmpty(filter))
        {
            RefreshLanguageList();
            return;
        }

        var sp = ((App)Application.Current!).Services;
        var langService = sp.GetRequiredService<ILanguageService>();
        var currentPairs = langService.GetPairs();

        // 1. Фильтруем имеющиеся
        var filteredExisting = currentPairs
            .Where(p => MatchesFilter(p, filter))
            .Select(p => new LanguageDisplayItem(p, false));

        // 2. Генерируем потенциальные
        var potential = GeneratePotentialPairs(filter)
            .Where(p => !currentPairs.Any(cp => cp.Source == p.Source && cp.Target == p.Target))
            .Select(p => new LanguageDisplayItem(p, true));

        var result = filteredExisting.Concat(potential).ToList();
        LanguageSelector.ItemsSource = result;
        if (result.Any())
        {
            LanguageSelector.IsDropDownOpen = true;
        }
    }

    private bool MatchesFilter(LanguagePair p, string filter)
    {
        // Упрощенная проверка для существующих
        return p.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private IEnumerable<LanguagePair> GeneratePotentialPairs(string filter)
    {
        string? srcFilter = null;
        string? tgtFilter = null;

        int dashIndex = filter.IndexOf('-');
        if (dashIndex >= 0)
        {
            srcFilter = filter.Substring(0, dashIndex).Trim();
            tgtFilter = filter.Substring(dashIndex + 1).Trim();
        }
        else
        {
            srcFilter = filter;
            tgtFilter = filter;
        }

        var sources = FilterCodes(SupportedLanguages.SourceLanguages, srcFilter);
        var targets = FilterCodes(SupportedLanguages.TargetLanguages, tgtFilter);

        if (dashIndex >= 0)
        {
            // Если есть разделитель, комбинируем отфильтрованные источники и цели
            foreach (var s in sources)
            foreach (var t in targets)
            {
                if (s != t) yield return new LanguagePair(s, t);
            }
        }
        else
        {
            // Если нет разделителя, предлагаем варианты где либо источник, либо цель совпадает (обычно auto-X)
            foreach (var t in targets)
            {
                if (t != "auto") yield return new LanguagePair("auto", t);
            }
        }
    }

    private List<string> FilterCodes(IEnumerable<string> codes, string? filter)
    {
        if (string.IsNullOrEmpty(filter)) return codes.ToList();

        return codes.Where(c => 
        {
            if (filter.Length <= 2)
            {
                // Фильтр по коду или по началу названия
                if (c.Contains(filter, StringComparison.OrdinalIgnoreCase)) return true;
                if (SupportedLanguages.Languages.TryGetValue(c, out var name) && name.Contains(filter, StringComparison.OrdinalIgnoreCase)) return true;
                if (c == "auto" && "автоматически".Contains(filter, StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            }
            else
            {
                // Фильтр по полному названию
                if (SupportedLanguages.Languages.TryGetValue(c, out var name) && name.Contains(filter, StringComparison.OrdinalIgnoreCase)) return true;
                if (c == "auto" && "автоматически".Contains(filter, StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            }
        }).ToList();
    }

    public async void OnRemoveLanguagePair(LanguagePair pair)
    {
        if (await this.ShowConfirmAsync("Удаление", $"Вы уверены, что хотите удалить пару {pair.DisplayName}?"))
        {
            var sp = ((App)Application.Current!).Services;
            var langService = sp.GetRequiredService<ILanguageService>();
            langService.RemovePair(pair);
            RefreshLanguageList();
        }
    }

    public record LanguageDisplayItem(LanguagePair Pair, bool IsNew)
    {
        public string DisplayName => IsNew ? $"+ {Pair.DisplayName}" : Pair.DisplayName;
    }

    public void SetOriginalText(string text)
    {
        OriginalBox.Text = text;
    }

    private async void OnOriginalTextChanged(object? sender, TextChangedEventArgs e)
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

            var sp = ((App)Application.Current!).Services;
            var translator = sp.GetRequiredService<ITranslator>();
            var langService = sp.GetRequiredService<ILanguageService>();
            var pair = langService.GetCurrentPair();
            
            var translated = await translator.TranslateAsync(text, pair.Source, pair.Target, ct);
            
            if (!ct.IsCancellationRequested)
            {
                TranslatedBox.Text = translated;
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

    private async void OnAddClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            var sp = ((App)Application.Current!).Services;
            var sink = sp.GetRequiredService<IExamplesSink>();
            await sink.AddAsync(OriginalBox.Text ?? "", TranslatedBox.Text ?? "", note: null, default);
        }
        catch (Exception ex)
        {
            await this.ShowMessageAsync("Ошибка", ex.Message); // helper-диалог, реализуйте по вкусу
        }
    }
}

// Небольшой helper для доступа к DI из окна:
static class AppServicesExtensions
{
    public static IServiceProvider Services(this Application app)
        => ((App)app).GetServices();
    public static IServiceProvider GetServices(this App app)
        => app?.Services;
}

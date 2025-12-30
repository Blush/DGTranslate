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
    private List<LanguageDisplayItem> _allItems = new();

    private TextBox? _languageSearchBox;

    public MainWindow()
    {
        InitializeComponent();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Hide(); };
        OriginalBox.TextChanged += OnOriginalTextChanged;

        LanguageSelector.TemplateApplied += (s, e) =>
        {
            _languageSearchBox = e.NameScope.Find<TextBox>("LanguageSearchBox");
            if (_languageSearchBox != null)
            {
                _languageSearchBox.TextChanged += OnLanguageSearchChanged;
                _languageSearchBox.AddHandler(KeyDownEvent, (s, e) =>
                {
                    if (e.Key == Key.Space)
                    {
                        e.Handled = true;
                        var tb = (TextBox)s!;
                        int caret = tb.CaretIndex;
                        string text = tb.Text ?? "";
                        tb.Text = text.Insert(caret, " ");
                        tb.CaretIndex = caret + 1;
                    }
                    else if (e.Key == Key.Enter)
                    {
                        e.Handled = true;
                        if (LanguageSelector.ItemsSource is IEnumerable<LanguageDisplayItem> items)
                        {
                            var firstItem = items.FirstOrDefault();
                            if (firstItem != null)
                            {
                                LanguageSelector.SelectedItem = firstItem;
                                LanguageSelector.IsDropDownOpen = false;
                                _languageSearchBox.Text = "";
                            }
                        }
                    }
                }, RoutingStrategies.Tunnel);
            }
        };

        LanguageSelector.DropDownOpened += (s, e) =>
        {
            _languageSearchBox?.Focus();
        };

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
                if (_languageSearchBox != null) _languageSearchBox.Text = ""; // Clear filter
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
        var rawText = _languageSearchBox?.Text ?? "";
        
        if (string.IsNullOrWhiteSpace(rawText))
        {
            RefreshLanguageList();
            return;
        }

        var filter = rawText; // Не тримим, так как пробел - разделитель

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
        
        // Проверяем, изменился ли список, чтобы избежать лишних перерисовок и мерцания
        var currentItems = LanguageSelector.ItemsSource as IEnumerable<LanguageDisplayItem>;
        bool itemsChanged = currentItems == null || !result.SequenceEqual(currentItems);

        if (itemsChanged)
        {
            LanguageSelector.ItemsSource = result;
        }
        
        if (result.Any() && !LanguageSelector.IsDropDownOpen)
        {
            LanguageSelector.IsDropDownOpen = true;
        }

        // Возвращаем фокус если он потерян при обновлении ItemsSource
        if (itemsChanged)
        {
            _languageSearchBox?.Focus();
        }
    }

    private bool MatchesFilter(LanguagePair p, string filter)
    {
        if (string.IsNullOrWhiteSpace(filter)) return true;

        var match = System.Text.RegularExpressions.Regex.Match(filter, @"^(?<src>\S+)?\s+[-\s]*(?<tgt>.*)$");
        if (match.Success)
        {
            var srcFilter = match.Groups["src"].Value.Trim();
            var tgtFilter = match.Groups["tgt"].Value.Trim();

            bool srcOk = string.IsNullOrEmpty(srcFilter) || 
                         p.Source.Contains(srcFilter, StringComparison.OrdinalIgnoreCase) ||
                         (SupportedLanguages.Languages.TryGetValue(p.Source, out var sName) && sName.Contains(srcFilter, StringComparison.OrdinalIgnoreCase));
            
            bool tgtOk = string.IsNullOrEmpty(tgtFilter) || 
                         p.Target.Contains(tgtFilter, StringComparison.OrdinalIgnoreCase) ||
                         (SupportedLanguages.Languages.TryGetValue(p.Target, out var tName) && tName.Contains(tgtFilter, StringComparison.OrdinalIgnoreCase));

            return srcOk && tgtOk;
        }

        var f = filter.Trim();
        return p.DisplayName.Contains(f, StringComparison.OrdinalIgnoreCase) ||
               (SupportedLanguages.Languages.TryGetValue(p.Source, out var sn) && sn.Contains(f, StringComparison.OrdinalIgnoreCase)) ||
               (SupportedLanguages.Languages.TryGetValue(p.Target, out var tn) && tn.Contains(f, StringComparison.OrdinalIgnoreCase));
    }

    private IEnumerable<LanguagePair> GeneratePotentialPairs(string filter)
    {
        string? srcFilter = null;
        string? tgtFilter = null;
        bool hasSeparator = false;

        // Регулярное выражение:
        // ^(?<src>\S+)? - начало строки, необязательная группа непробельных символов (исходный язык)
        // \s+ - хотя бы один пробел (разделитель)
        // [-\s]* - необязательные тире или пробелы после первого пробела
        // (?<tgt>.*)$ - всё остальное до конца строки (целевой язык)
        var match = System.Text.RegularExpressions.Regex.Match(filter, @"^(?<src>\S+)?\s+[-\s]*(?<tgt>.*)$");

        if (match.Success)
        {
            hasSeparator = true;
            srcFilter = match.Groups["src"].Value.Trim();
            tgtFilter = match.Groups["tgt"].Value.Trim();
        }
        else
        {
            srcFilter = filter.Trim();
            tgtFilter = filter.Trim();
        }

        var sources = FilterCodes(SupportedLanguages.SourceLanguages, srcFilter);
        var targets = FilterCodes(SupportedLanguages.TargetLanguages, tgtFilter);

        if (hasSeparator)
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

using System;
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

    public MainWindow()
    {
        InitializeComponent();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Hide(); };
        OriginalBox.TextChanged += OnOriginalTextChanged;

        // Инициализация селектора языков
        var sp = ((App)Application.Current!).Services;
        var langService = sp.GetRequiredService<ILanguageService>();
        
        LanguageSelector.ItemsSource = langService.GetPairs();
        LanguageSelector.SelectedItem = langService.GetCurrentPair();
        LanguageSelector.SelectionChanged += (s, e) =>
        {
            if (LanguageSelector.SelectedItem is LanguagePair selected)
            {
                langService.SetCurrentPair(selected);
                // Принудительно запускаем перевод при смене языка
                OnOriginalTextChanged(null, null!);
            }
        };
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

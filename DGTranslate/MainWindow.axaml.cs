using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Core;
using Microsoft.Extensions.DependencyInjection;

namespace DGTranslate;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Hide(); };
    }

    public void SetTexts(string original, string translated)
    {
        OriginalBox.Text = original;
        TranslatedBox.Text = translated;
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

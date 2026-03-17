using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using DGTranslate.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DGTranslate.Presentation;

public partial class MainWindow : Window
{
    public bool HideInsteadOfClose { get; set; } = true;

    public MainWindow()
    {
        InitializeComponent();
        
        DataContext = ((App)Application.Current!).Services.GetRequiredService<MainViewModel>();

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Hide();
            if (e.Key == Key.F1) OnHelpClick(null, null!);
        };

        OriginalBox.KeyDown += (sender, e) =>
        {
            if (e.Key is Key.Enter or Key.Tab or Key.Space)
            {
                (DataContext as MainViewModel)?.TriggerTranslation();
            }
        };

        Closing += (sender, e) =>
        {
            if (!HideInsteadOfClose)
            {
                return;
            }

            e.Cancel = true;
            Hide();
        };
    }

    private void OnHelpClick(object? sender, RoutedEventArgs e)
    {
        var helpWindow = new HelpWindow();
        helpWindow.Show(this);
    }

    private void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        var settingsWindow = new SettingsWindow();
        settingsWindow.ShowDialog(this);
    }

    private void OnFavoriteToggleClick(object? sender, RoutedEventArgs e)
    {
        (DataContext as MainViewModel)?.ToggleFavorite();
    }

    public void SetOriginalText(string text)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.OriginalText = text;
        }
    }
}

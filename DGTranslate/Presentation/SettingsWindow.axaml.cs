using System.ComponentModel;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using DGTranslate.Services;
using DGTranslate.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DGTranslate.Presentation;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _vm;

    public SettingsWindow()
    {
        InitializeComponent();
        var services = ((App)Application.Current!).Services;
        _vm = new SettingsViewModel(
            services.GetRequiredService<Core.KeyboardOptions>(),
            services.GetRequiredService<IKeyboardLayoutService>(),
            services.GetRequiredService<IAppSettingsStore>(),
            services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(),
            services.GetRequiredService<IUiLocalizationService>());
        DataContext = _vm;

        Closing += OnClosing;
    }

    private async void OnOkClick(object? sender, RoutedEventArgs e)
    {
        await _vm.SaveAsync();
        Close();
    }

    private async void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        if (!await ConfirmDiscardIfNeeded()) return;
        _vm.Reset();
        Close();
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!await ConfirmDiscardIfNeeded())
        {
            e.Cancel = true;
            return;
        }

        _vm.Reset();
    }

    private async Task<bool> ConfirmDiscardIfNeeded()
    {
        if (!_vm.HasChanges) return true;

        return await this.ShowConfirmAsync(
            title: (string)Application.Current!.Resources["Settings_DiscardTitle"]!,
            message: (string)Application.Current!.Resources["Settings_DiscardMessage"]!,
            okText: (string)Application.Current!.Resources["Settings_DiscardOk"]!,
            cancelText: (string)Application.Current!.Resources["Settings_DiscardCancel"]!);
    }
}

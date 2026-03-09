using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Core;
using DGTranslate.Resources;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Reflection;

namespace DGTranslate.Presentation;

public partial class HelpWindow : Window
{
    public HelpWindow()
    {
        InitializeComponent();
        SetBuildVersion();
        ApplySettings();
        KeyDown += (s, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Escape) Close();
        };

        // Close when focus is lost (click outside)
        Deactivated += (s, e) =>
        {
            if (IsVisible)
            {
                Close();
            }
        };

        // On close, force focus back to the owner.
        // Use Dispatcher.Post so activation happens after the OS processes the close.
        Closed += (s, e) =>
        {
            if (Owner is Window owner)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    owner.Activate();
                    owner.Focus();
                });
            }
        };
    }

    private void ApplySettings()
    {
        var options = ((App)Application.Current!).Services.GetRequiredService<KeyboardOptions>();

        if (!options.AllowQuickTranslate)
        {
            DoubleCtrlText.Text = AppResources.GetString("HelpWindow_DisabledQuickTranslate", "Quick translate is disabled in settings.");
        }

        if (!options.AllowSwitchLanguage)
        {
            LeftCtrlText.Text = AppResources.GetString("HelpWindow_DisabledSwitchLanguage", "Layout switching is disabled in settings.");
            RightCtrlText.Text = AppResources.GetString("HelpWindow_DisabledSwitchLanguage", "Layout switching is disabled in settings.");
        }
        else
        {
            if (options.SwitchLanguageScheme == SwitchLanguageScheme.DualControlShift)
            {
                LeftCtrlLabel.Text = AppResources.GetString("HelpWindow_LeftCtrlLabelShift", "Shift + Left Ctrl");
                RightCtrlLabel.Text = AppResources.GetString("HelpWindow_RightCtrlLabelShift", "Shift + Right Ctrl");
            }
        }

        SettingsHintText.Text = AppResources.GetString("HelpWindow_SettingsHint", "Use the gear button to open settings.");
    }

    private void SetBuildVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var version = assembly.GetName().Version?.ToString() ?? "unknown";
        BuildVersionText.Text = $"Build: {version}";
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}

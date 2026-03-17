using System;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Core;
using DGTranslate.Resources;
using DGTranslate.Services;
using DGTranslate.Presentation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Settings.Configuration;

namespace DGTranslate;

public partial class App : Application
{
    private IHost? _host;
    private MainWindow? _window;
    private ILogger<App>? _logger;
    public IServiceProvider Services => _host!.Services; // careful: after _host.Start()
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            throw new InvalidOperationException("Classic desktop lifetime is required.");

        // Prevent full application shutdown when the window closes
        desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnExplicitShutdown;
        desktop.Exit += DesktopOnExit;

        // 1) DI/Host (short and without HostedService)
        _host = Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration((hostingContext, config) =>
            {
                config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                config.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
                config.AddEnvironmentVariables();
            })
            .UseSerilog((hostContext, services, loggerConfiguration) =>
            {
                var options = new ConfigurationReaderOptions(
                    typeof(Serilog.FileLoggerConfigurationExtensions).Assembly);

                loggerConfiguration.ReadFrom.Configuration(hostContext.Configuration, options)
                    .ReadFrom.Services(services);
            })
            .ConfigureServices((hostContext, services) =>
            {
                // Configuration
                services.Configure<TranslatorOptions>(hostContext.Configuration.GetSection("Translator"));
                services.Configure<KeyboardOptions>(hostContext.Configuration.GetSection("Keyboard"));

                // Platform interface implementations (Windows)
                services.AddWindowsPlatformServices();

                // Use cases
                services.AddSingleton<CaptureUseCase>();
            })
            .Build();

        _host.Start();
        _logger = _host.Services.GetService<ILogger<App>>();

        ApplyUiLanguage();

        // 2) Window (start hidden, show via hotkey)
        _window = new MainWindow();
        _window.Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://DGTranslate/Assets/app-icon.png")));
        desktop.MainWindow = _window;

        // 3) Wire UI actions to hotkeys
        var hotkeyActions = _host.Services.GetRequiredService<HotkeyActions>();
        var capture = _host.Services.GetRequiredService<CaptureUseCase>();
        var convertLayout = _host.Services.GetRequiredService<ConvertLayoutUseCase>();

        // Text capture handler (shared for all triggers)
        Action captureAction = async () =>
        {
            try
            {
                // Run the use case: copy the selection
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var text = await capture.RunAsync(cts.Token);
                if (text is null) return;

                // Update UI and show the window
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    _window!.SetOriginalText(text);
                    if (!_window.IsVisible) _window.Show();
                    _window.Activate();
                });
            }
            catch (OperationCanceledException)
            {
                // User/action timeout cancellation is expected and should not crash the app.
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Capture hotkey action failed.");
            }
        };

        hotkeyActions.Capture = captureAction;
        hotkeyActions.ConvertLastWord = async () =>
        {
            await convertLayout.RunAsync(true, CancellationToken.None);
        };
        hotkeyActions.ConvertSelection = async () =>
        {
            await convertLayout.RunAsync(false, CancellationToken.None);
        };

        // 4) Esc -> Hide inside the window (see MainWindow.cs)

        UpdateAutostartMenu();

        base.OnFrameworkInitializationCompleted();
    }

    private async void DesktopOnExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        if (_host == null) return;
        await _host.StopAsync();
        _host.Dispose();
    }

    private void UpdateAutostartMenu()
    {
        var autostart = _host!.Services.GetRequiredService<IAutostartService>();
        var isEnabled = autostart.IsAutostartEnabled();
        
        var trayIcon = TrayIcon.GetIcons(this).FirstOrDefault();
        var autostartLabel = AppResources.GetString("TrayMenu_Autostart", "Autostart");
        if (trayIcon?.Menu?.Items.FirstOrDefault(i => i is NativeMenuItem n && n.Header?.ToString()?.Contains(autostartLabel) == true) is NativeMenuItem menuItem)
        {
            menuItem.Header = isEnabled
                ? AppResources.GetString("TrayMenu_AutostartChecked", "✓ Autostart")
                : autostartLabel;
        }
    }

    private void MenuAutostart_OnClick(object? sender, EventArgs e)
    {
        var autostart = _host!.Services.GetRequiredService<IAutostartService>();
        var isEnabled = autostart.IsAutostartEnabled();
        autostart.SetAutostart(!isEnabled);
        UpdateAutostartMenu();
    }

    private void TrayIcon_OnClicked(object? sender, EventArgs e)
    {
        ShowMainWindow();
    }

    private void MenuExpand_OnClick(object? sender, EventArgs e)
    {
        ShowMainWindow();
    }

    private void MenuExit_OnClick(object? sender, EventArgs e)
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }

    private void ShowMainWindow()
    {
        if (_window != null)
        {
            if (!_window.IsVisible) _window.Show();
            _window.Activate();
            _window.WindowState = Avalonia.Controls.WindowState.Normal;
        }
    }

    private void ApplyUiLanguage()
    {
        var config = _host!.Services.GetRequiredService<IConfiguration>();
        var uiLanguage = config.GetSection("UI")["Language"] ?? "en";
        _host!.Services.GetRequiredService<IUiLocalizationService>().ApplyLanguage(uiLanguage);
    }
}

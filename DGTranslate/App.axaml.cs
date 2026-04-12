using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Core;
using DGTranslate.Presentation;
using DGTranslate.Services;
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
    private UiIpcServer? _uiIpcServer;
    private ILogger<App>? _logger;
    private long _showRequestSeq;

    public IServiceProvider Services => _host!.Services;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            throw new InvalidOperationException("Classic desktop lifetime is required.");

        desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnMainWindowClose;
        desktop.Exit += DesktopOnExit;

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
                services.Configure<TranslatorOptions>(hostContext.Configuration.GetSection("Translator"));
                services.Configure<KeyboardOptions>(hostContext.Configuration.GetSection("Keyboard"));
                services.AddWindowsPlatformServices(enableObservers: false, enableUiIntegration: true);
            })
            .Build();

        _host.Start();
        _logger = _host.Services.GetRequiredService<ILogger<App>>();
        RegisterGlobalExceptionHandlers();
        ApplyUiLanguage();
        ConfigureUiMode(desktop);
        StartUiIpcServer();

        base.OnFrameworkInitializationCompleted();
    }

    private void ConfigureUiMode(IClassicDesktopStyleApplicationLifetime desktop)
    {
        TrayIcon.SetIcons(this, new TrayIcons());

        _window = new MainWindow();
        _window.HideInsteadOfClose = false;
        _window.Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://DGTranslate/Assets/app-icon.png")));
        desktop.MainWindow = _window;

        if (!string.IsNullOrWhiteSpace(Program.InitialText))
        {
            _window.SetOriginalText(Program.InitialText);
        }

        _window.Show();
        _window.Activate();
    }

    private async void DesktopOnExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        _uiIpcServer?.Dispose();

        if (_host == null) return;
        await _host.StopAsync();
        _host.Dispose();
    }

    private void RegisterGlobalExceptionHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                _logger?.LogCritical(ex, "Unhandled AppDomain exception. IsTerminating: {IsTerminating}", args.IsTerminating);
            }
            else
            {
                _logger?.LogCritical("Unhandled AppDomain exception object is not an Exception. IsTerminating: {IsTerminating}", args.IsTerminating);
            }

            if (args.IsTerminating)
            {
                Log.CloseAndFlush();
            }
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _logger?.LogError(args.Exception, "Unobserved task exception.");
            args.SetObserved();
        };

        Dispatcher.UIThread.UnhandledException += (_, args) =>
        {
            _logger?.LogCritical(args.Exception, "Unhandled exception on Avalonia UI thread.");
        };
    }

    private void StartUiIpcServer()
    {
        _uiIpcServer = new UiIpcServer(
            text =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    ShowMainWindow("ipc-show");
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        _window?.SetOriginalText(text);
                    }
                });
            },
            () =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                    {
                        desktop.Shutdown();
                    }
                });
            });

        _uiIpcServer.Start();
    }

    private void MenuAutostart_OnClick(object? sender, EventArgs e)
    {
        if (_host is null)
        {
            return;
        }

        var autostart = _host.Services.GetRequiredService<IAutostartService>();
        var isEnabled = autostart.IsAutostartEnabled();
        autostart.SetAutostart(!isEnabled);
    }

    private void TrayIcon_OnClicked(object? sender, EventArgs e)
    {
        ShowMainWindow("tray-click");
    }

    private void MenuExpand_OnClick(object? sender, EventArgs e)
    {
        ShowMainWindow("tray-menu-expand");
    }

    private void MenuExit_OnClick(object? sender, EventArgs e)
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }

    private void ShowMainWindow(string reason = "unknown")
    {
        if (_window != null)
        {
            var seq = Interlocked.Increment(ref _showRequestSeq);
            _logger?.LogDebug(
                "ShowMainWindow request #{Seq}. reason={Reason} isVisible={IsVisible} windowState={WindowState}",
                seq,
                reason,
                _window.IsVisible,
                _window.WindowState);

            if (!_window.IsVisible)
            {
                _window.Show();
            }

            if (_window.WindowState == Avalonia.Controls.WindowState.Minimized)
            {
                _window.WindowState = Avalonia.Controls.WindowState.Normal;
            }

            _window.Activate();
            ForceForeground(_window, seq, reason);
        }
    }

    private void ApplyUiLanguage()
    {
        var config = _host!.Services.GetRequiredService<IConfiguration>();
        var uiLanguage = config.GetSection("UI")["Language"] ?? "en";
        _host.Services.GetRequiredService<IUiLocalizationService>().ApplyLanguage(uiLanguage);
    }

    private void ForceForeground(Window window, long seq, string reason)
    {
        var platformHandle = window.TryGetPlatformHandle();
        if (platformHandle == null || platformHandle.Handle == IntPtr.Zero)
        {
            _logger?.LogWarning(
                "ForceForeground skipped for request #{Seq}. reason={Reason}. No platform handle.",
                seq,
                reason);
            return;
        }

        var hwnd = platformHandle.Handle;
        var foregroundBefore = GetForegroundWindow();

        _logger?.LogDebug(
            "ForceForeground start #{Seq}. reason={Reason} hwnd=0x{Hwnd:X} foregroundBefore=0x{ForegroundBefore:X}",
            seq,
            reason,
            hwnd.ToInt64(),
            foregroundBefore.ToInt64());

        if (IsIconic(hwnd))
        {
            var restored = ShowWindow(hwnd, SW_RESTORE);
            _logger?.LogDebug(
                "ForceForeground #{Seq}: ShowWindow(SW_RESTORE)={Restored} lastError={LastError}",
                seq,
                restored,
                Marshal.GetLastWin32Error());
        }

        var topMostSet = SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE);
        var topMostErr = Marshal.GetLastWin32Error();

        var notTopMostSet = SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE);
        var notTopMostErr = Marshal.GetLastWin32Error();

        var foregroundSet = SetForegroundWindow(hwnd);
        var foregroundErr = Marshal.GetLastWin32Error();
        var foregroundAfter = GetForegroundWindow();

        _logger?.LogInformation(
            "ForceForeground end #{Seq}. topMostSet={TopMostSet} topMostErr={TopMostErr} notTopMostSet={NotTopMostSet} notTopMostErr={NotTopMostErr} setForeground={SetForeground} setForegroundErr={SetForegroundErr} foregroundAfter=0x{ForegroundAfter:X}",
            seq,
            topMostSet,
            topMostErr,
            notTopMostSet,
            notTopMostErr,
            foregroundSet,
            foregroundErr,
            foregroundAfter.ToInt64());
    }

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private static readonly IntPtr HWND_NOTOPMOST = new(-2);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const int SW_RESTORE = 9;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
}

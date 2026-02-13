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
using Core.Input;
using DGTranslate.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DGTranslate;

public partial class App : Application
{
    private IHost? _host;
    private MainWindow? _window;
    public IServiceProvider Services => _host!.Services; // аккуратно: после _host.Start()
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            throw new InvalidOperationException("Classic desktop lifetime is required.");

        // Предотвращаем полное закрытие приложения при закрытии окна
        desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnExplicitShutdown;

        // 1) DI/Host (коротко и без HostedService)
        _host = Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration((hostingContext, config) =>
            {
                config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                config.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
                config.AddEnvironmentVariables();
            })
            .ConfigureServices((hostContext, services) =>
            {
                // Конфигурация
                services.Configure<TranslatorOptions>(hostContext.Configuration.GetSection("Translator"));
                services.Configure<KeyboardOptions>(hostContext.Configuration.GetSection("Keyboard"));

                // Реализации платформенных интерфейсов (Windows)
                services.AddWindowsPlatformServices();

                // Интеграции (заглушки/реальные)
                // services.AddSingleton<ITranslator, HttpTranslator>();            // TODO
                // services.AddSingleton<IExamplesSink, HttpExamplesSink>();        // TODO

                // Юзкейсы
                services.AddSingleton<CaptureUseCase>();
            })
            .Build();

        _host.Start();

        // 2) Окно (стартуем скрыто, покажем по хоткею)
        _window = new MainWindow();
        _window.Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://DGTranslate/Assets/app-icon.png")));
        desktop.MainWindow = _window;

        // 3) Регистрируем глобальный триггер (Double Ctrl)
        var hotkeys = _host.Services.GetRequiredService<IHotkeyService>();
        var capture = _host.Services.GetRequiredService<CaptureUseCase>();
        var convertLayout = _host.Services.GetRequiredService<ConvertLayoutUseCase>();

        // Обработчик захвата текста (общий для всех триггеров)
        Action captureAction = async () =>
        {
            // Вызов юзкейса – скопировать выделение
            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var text = await capture.RunAsync(cts.Token);
            if (text is null) return;

            // Обновить UI и показать окно
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _window!.SetOriginalText(text);
                if (!_window.IsVisible) _window.Show();
                _window.Activate();
            });
        };

        // Передаем пустой хоткей, так как WinKeyboardHookService ловит Double Ctrl внутри себя
        hotkeys.Register(HotkeyTrigger.DoubleCtrl, captureAction);

        // Break для конвертации раскладки последнего слова
        hotkeys.Register(HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.None, KeyboardConstants.VK_PAUSE)), async () =>
        {
            await convertLayout.RunAsync(true, CancellationToken.None);
        });

        // Shift + Break для конвертации произвольного выделения
        hotkeys.Register(HotkeyTrigger.FromHotkey(new Hotkey(HotkeyModifiers.Shift, KeyboardConstants.VK_PAUSE)), async () =>
        {
            await convertLayout.RunAsync(false, CancellationToken.None);
        });

        // 4) Esc -> Hide внутри окна (см. MainWindow.cs)

        UpdateAutostartMenu();

        base.OnFrameworkInitializationCompleted();
    }

    private void UpdateAutostartMenu()
    {
        var autostart = _host!.Services.GetRequiredService<IAutostartService>();
        var isEnabled = autostart.IsAutostartEnabled();
        
        var trayIcon = TrayIcon.GetIcons(this).FirstOrDefault();
        if (trayIcon?.Menu?.Items.FirstOrDefault(i => i is NativeMenuItem n && n.Header?.ToString()?.Contains("Автостарт") == true) is NativeMenuItem menuItem)
        {
            menuItem.Header = isEnabled ? "✓ Автостарт" : "Автостарт";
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
}

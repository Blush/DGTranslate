using System;
using System.Threading;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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

                // Реализации платформенных интерфейсов (Windows)
                services.AddWindowsPlatformServices();

                // Интеграции (заглушки/реальные)
                // services.AddSingleton<ITranslator, HttpTranslator>();            // TODO
                // services.AddSingleton<IExamplesSink, HttpExamplesSink>();        // TODO

                // Юзкейсы
                services.AddSingleton<CaptureAndTranslateUseCase>();
            })
            .Build();

        _host.Start();

        // 2) Окно (стартуем скрыто, покажем по хоткею)
        _window = new MainWindow();
        desktop.MainWindow = _window;

        // 3) Регистрируем глобальный хоткей Ctrl+Shift+T
        var hk = new Hotkey(HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, KeyCode.Z);
        var hotkeys = _host.Services.GetRequiredService<IHotkeyService>();
        var capture = _host.Services.GetRequiredService<CaptureAndTranslateUseCase>();

        hotkeys.Register(hk, async () =>
        {
            // Вызов юзкейса – скопировать выделение, перевести
            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var pair = await capture.RunAsync(lang: "ru", cts.Token);
            if (pair is null) return;

            // Обновить UI и показать окно
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _window!.SetTexts(pair.Value.original, pair.Value.translated);
                if (!_window.IsVisible) _window.Show();
                _window.Activate();
            });
        });

        // 4) Esc -> Hide внутри окна (см. MainWindow.cs)

        base.OnFrameworkInitializationCompleted();
    }
}
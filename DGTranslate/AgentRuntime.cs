using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Core;
using DGTranslate.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Settings.Configuration;

namespace DGTranslate;

internal static class AgentRuntime
{
    public static void Run()
    {
        using var host = BuildHost();
        host.Start();

        var logger = host.Services.GetService<ILoggerFactory>()?.CreateLogger("AgentRuntime");
        ConfigureHotkeyActions(host, logger);

        using var tray = new AgentTrayContext(host.Services, logger);
        Application.Run(tray);

        host.StopAsync().GetAwaiter().GetResult();
    }

    private static IHost BuildHost()
    {
        return Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration((_, config) =>
            {
                config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                config.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
                config.AddEnvironmentVariables();
            })
            .UseSerilog((hostContext, services, loggerConfiguration) =>
            {
                var options = new ConfigurationReaderOptions(typeof(Serilog.FileLoggerConfigurationExtensions).Assembly);
                loggerConfiguration.ReadFrom.Configuration(hostContext.Configuration, options)
                    .ReadFrom.Services(services);
            })
            .ConfigureServices((hostContext, services) =>
            {
                services.Configure<TranslatorOptions>(hostContext.Configuration.GetSection("Translator"));
                services.Configure<KeyboardOptions>(hostContext.Configuration.GetSection("Keyboard"));
                services.AddWindowsPlatformServices(enableObservers: true, enableUiIntegration: false);
            })
            .Build();
    }

    private static void ConfigureHotkeyActions(IHost host, Microsoft.Extensions.Logging.ILogger? logger)
    {
        var hotkeyActions = host.Services.GetRequiredService<HotkeyActions>();
        var capture = host.Services.GetRequiredService<CaptureUseCase>();
        var convertLayout = host.Services.GetRequiredService<ConvertLayoutUseCase>();

        hotkeyActions.Capture = () =>
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
                    var text = await capture.RunAsync(cts.Token);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        UiProcessLauncher.Launch(text);
                    }
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception ex)
                {
                    logger?.LogError(ex, "Capture hotkey action failed.");
                }
            });
        };

        hotkeyActions.ConvertLastWord = () =>
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await convertLayout.RunAsync(true, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    logger?.LogError(ex, "ConvertLastWord hotkey action failed.");
                }
            });
        };

        hotkeyActions.ConvertSelection = () =>
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await convertLayout.RunAsync(false, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    logger?.LogError(ex, "ConvertSelection hotkey action failed.");
                }
            });
        };
    }
}

internal sealed class AgentTrayContext : ApplicationContext
{
    private readonly IServiceProvider _services;
    private readonly Microsoft.Extensions.Logging.ILogger? _logger;
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _autostartMenuItem;

    public AgentTrayContext(IServiceProvider services, Microsoft.Extensions.Logging.ILogger? logger)
    {
        _services = services;
        _logger = logger;

        var menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Open", null, (_, _) => OpenUi()));
        _autostartMenuItem = new ToolStripMenuItem("Autostart", null, (_, _) => ToggleAutostart());
        _autostartMenuItem.CheckOnClick = false;
        menu.Items.Add(_autostartMenuItem);
        menu.Items.Add(new ToolStripMenuItem("Exit", null, (_, _) => ExitThread()));

        _notifyIcon = new NotifyIcon
        {
            Icon = TryResolveIcon(),
            Text = "DGTranslate",
            Visible = true,
            ContextMenuStrip = menu
        };
        _notifyIcon.DoubleClick += (_, _) => OpenUi();

        UpdateAutostartMenu();
    }

    protected override void ExitThreadCore()
    {
        UiIpcClient.TryShutdownRunningInstance();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        base.ExitThreadCore();
    }

    private void OpenUi()
    {
        try
        {
            UiProcessLauncher.Launch(null);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to launch UI process.");
        }
    }

    private void ToggleAutostart()
    {
        var autostart = _services.GetRequiredService<IAutostartService>();
        var isEnabled = autostart.IsAutostartEnabled();
        autostart.SetAutostart(!isEnabled);
        UpdateAutostartMenu();
    }

    private void UpdateAutostartMenu()
    {
        var autostart = _services.GetRequiredService<IAutostartService>();
        var isEnabled = autostart.IsAutostartEnabled();
        _autostartMenuItem.Text = "Autostart";
        _autostartMenuItem.Checked = isEnabled;
    }

    private static Icon? TryResolveIcon()
    {
        foreach (var path in GetIconCandidatePaths())
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                continue;
            }

            try
            {
                var extracted = Icon.ExtractAssociatedIcon(path);
                if (extracted != null)
                {
                    return extracted;
                }
            }
            catch
            {
            }
        }

        var iconFilePath = Path.Combine(AppContext.BaseDirectory, "app-icon.ico");
        try
        {
            if (File.Exists(iconFilePath))
            {
                return new Icon(iconFilePath);
            }
        }
        catch
        {
        }

        return SystemIcons.Application;
    }

    private static string?[] GetIconCandidatePaths()
    {
        var processPath = Environment.ProcessPath;
        var entryAssemblyPath = Assembly.GetEntryAssembly()?.Location;

        if (!string.IsNullOrWhiteSpace(processPath) &&
            processPath.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(entryAssemblyPath))
        {
            var hostedExePath = Path.ChangeExtension(entryAssemblyPath, ".exe");
            return new[] { hostedExePath, entryAssemblyPath, processPath };
        }

        return new[] { processPath, entryAssemblyPath };
    }
}

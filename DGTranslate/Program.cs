using System;
using System.Diagnostics;
using System.Text;
using Avalonia;
using Microsoft.Extensions.Configuration;

namespace DGTranslate;

class Program
{
    private static UiInstanceGate? _uiInstanceGate;
    private static AgentInstanceGate? _agentInstanceGate;

    public static AppRunMode RunMode { get; private set; } = AppRunMode.Agent;
    public static string? InitialText { get; private set; }

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        ParseLaunchArgs(args);

        if (RunMode == AppRunMode.Agent)
        {
            _agentInstanceGate = AgentInstanceGate.TryAcquire();
            if (!_agentInstanceGate.IsPrimary)
            {
                UiProcessLauncher.Launch(null);
                return;
            }

            try
            {
                AgentRuntime.Run();
            }
            finally
            {
                _agentInstanceGate?.Dispose();
            }
            return;
        }

        _uiInstanceGate = UiInstanceGate.TryAcquire();
        if (!_uiInstanceGate.IsPrimary)
        {
            UiIpcClient.TryShowRunningInstance(InitialText, retries: 5, delayMs: 100);
            return;
        }

        try
        {
            BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            _uiInstanceGate?.Dispose();
        }
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .With(BuildWin32PlatformOptions())
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    private static Win32PlatformOptions BuildWin32PlatformOptions()
    {
        string preset = ReadAvaloniaPresetFromConfiguration();

        var options = new Win32PlatformOptions();

        switch (preset)
        {
            case "software":
                options.RenderingMode = new[]
                {
                    Win32RenderingMode.Software
                };
                options.CompositionMode = new[]
                {
                    Win32CompositionMode.RedirectionSurface
                };
                options.ShouldRenderOnUIThread = true;
                break;

            case "egl-redirection":
                options.RenderingMode = new[]
                {
                    Win32RenderingMode.AngleEgl,
                    Win32RenderingMode.Software
                };
                options.CompositionMode = new[]
                {
                    Win32CompositionMode.RedirectionSurface
                };
                break;

            case "egl-direct":
                options.RenderingMode = new[]
                {
                    Win32RenderingMode.AngleEgl,
                    Win32RenderingMode.Software
                };
                options.CompositionMode = new[]
                {
                    Win32CompositionMode.DirectComposition,
                    Win32CompositionMode.RedirectionSurface
                };
                break;

            case "egl-lowlatency":
                options.RenderingMode = new[]
                {
                    Win32RenderingMode.AngleEgl,
                    Win32RenderingMode.Software
                };
                options.CompositionMode = new[]
                {
                    Win32CompositionMode.LowLatencyDxgiSwapChain,
                    Win32CompositionMode.RedirectionSurface
                };
                break;

            case "wgl":
                options.RenderingMode = new[]
                {
                    Win32RenderingMode.Wgl,
                    Win32RenderingMode.Software
                };
                options.CompositionMode = new[]
                {
                    Win32CompositionMode.RedirectionSurface
                };
                break;

            default:
                options.RenderingMode = new[]
                {
                    Win32RenderingMode.AngleEgl,
                    Win32RenderingMode.Software
                };
                options.CompositionMode = new[]
                {
                    Win32CompositionMode.WinUIComposition,
                    Win32CompositionMode.DirectComposition,
                    Win32CompositionMode.RedirectionSurface
                };
                break;
        }

        Trace.WriteLine($"DGTranslate Avalonia preset: {preset}");
        return options;
    }

    private static string ReadAvaloniaPresetFromConfiguration()
    {
        try
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
                .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false)
                .Build();

            // Keep backward compatibility with a possible typo in the key name.
            string? value = configuration.GetSection("UI")["AvaloniaPreset"]
                            ?? configuration.GetSection("UI")["AvaloniaPresset"];

            return string.IsNullOrWhiteSpace(value)
                ? "default"
                : value.Trim().ToLowerInvariant();
        }
        catch
        {
            return "default";
        }
    }

    private static void ParseLaunchArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (arg.Equals("--ui", StringComparison.OrdinalIgnoreCase))
            {
                RunMode = AppRunMode.Ui;
                continue;
            }

            if (arg.StartsWith("--text64=", StringComparison.OrdinalIgnoreCase))
            {
                InitialText = TryDecodeBase64(arg.Substring("--text64=".Length));
                continue;
            }

            if (arg.Equals("--text64", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                InitialText = TryDecodeBase64(args[++i]);
            }
        }
    }

    private static string? TryDecodeBase64(string value)
    {
        try
        {
            var bytes = Convert.FromBase64String(value);
            return Encoding.UTF8.GetString(bytes);
        }
        catch
        {
            return null;
        }
    }
}

public enum AppRunMode
{
    Agent,
    Ui
}

// DGTranslate/Services/ServiceCollectionExtensions.cs

using Core;
using Core.Input;
using Microsoft.Extensions.DependencyInjection;

namespace DGTranslate.Services;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWindowsPlatformServices(this IServiceCollection services)
    {
        services.AddSingleton<IHotkeyService, WinHotkeyService>();
        services.AddSingleton<CaptureAndTranslateUseCase>();
        services.AddSingleton<IClipboardService, WinClipboardService>();
        services.AddSingleton<IInputService, WinInputService>();
        services.AddSingleton<ITranslator, WinTranslator>();
        // services.AddSingleton<IFocusService, WinFocusService>();
        return services;
    }
}
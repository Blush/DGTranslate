// DGTranslate/Services/ServiceCollectionExtensions.cs

using Core;
using Core.Input;
using Microsoft.Extensions.DependencyInjection;

namespace DGTranslate.Services;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWindowsPlatformServices(this IServiceCollection services)
    {
        services.AddSingleton<IHotkeyService, WinKeyboardHookService>();
        services.AddSingleton<CaptureUseCase>();
        services.AddSingleton<IClipboardService, WinClipboardService>();
        services.AddSingleton<ILanguageService, JsonLanguageService>();
        services.AddSingleton<IInputService, WinInputService>();
        services.AddSingleton<ITranslator, WinTranslator>();
        // services.AddSingleton<IFocusService, WinFocusService>();
        services.AddTransient<ViewModels.MainViewModel>();
        return services;
    }
}
// DGTranslate/Services/ServiceCollectionExtensions.cs

using Core;
using DGTranslate.Services.HotkeyHandlers;
using DGTranslate.Services.HotkeyProviders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DGTranslate.Services;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWindowsPlatformServices(
        this IServiceCollection services,
        bool enableObservers = true,
        bool enableUiIntegration = true)
    {
        services.AddSingleton<HotkeyActions>();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<KeyboardOptions>>().Value);

        if (enableObservers)
        {
            services.AddSingleton<IHotkeyHandlerFactory, WinHotkeyHandlerFactory>();
            services.AddSingleton<IHotkeyProvider, KeyboardOptionsHotkeyProvider>();
            services.AddSingleton<IHotkeyProvider, AppHotkeyProvider>();
            services.AddSingleton<WinKeyboardHookService>();
            services.AddSingleton<IHotkeyHandlerReloader>(sp => sp.GetRequiredService<WinKeyboardHookService>());
            services.AddHostedService(sp => sp.GetRequiredService<WinKeyboardHookService>());
        }
        else
        {
            services.AddSingleton<IHotkeyHandlerReloader, NoopHotkeyHandlerReloader>();
        }

        services.AddSingleton<CaptureUseCase>();
        services.AddSingleton<IClipboardService, WinClipboardService>();
        services.AddSingleton<ILanguageService, JsonLanguageService>();
        services.AddSingleton<IInputService, WinInputService>();
        services.AddSingleton<ITranslator, WinTranslator>();
        services.AddSingleton<IFocusService, WinFocusService>();
        services.AddSingleton<ILayoutProvider, WinLayoutProvider>();
        services.AddSingleton<ILayoutConversionService, LayoutConversionService>();
        services.AddSingleton<IAutostartService, WinAutostartService>();
        services.AddSingleton<IAppSettingsStore, AppSettingsStore>();
        if (enableUiIntegration)
        {
            services.AddSingleton<IUiAlertService, UiAlertService>();
            services.AddSingleton<IUiLocalizationService, UiLocalizationService>();
        }
        else
        {
            services.AddSingleton<IUiAlertService, NoopUiAlertService>();
            services.AddSingleton<IUiLocalizationService, NoopUiLocalizationService>();
        }
        services.AddSingleton<IKeyboardLayoutService, WinKeyboardLayoutService>();
        services.AddSingleton<ConvertLayoutUseCase>(sp => 
        {
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<KeyboardOptions>>().Value;
            return new ConvertLayoutUseCase(
                sp.GetRequiredService<IClipboardService>(),
                sp.GetRequiredService<IInputService>(),
                sp.GetRequiredService<IFocusService>(),
                sp.GetRequiredService<ILayoutConversionService>(),
                options);
        });
        services.AddTransient<ViewModels.MainViewModel>();
        return services;
    }
}

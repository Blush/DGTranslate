using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using DGTranslate;

namespace DGTranslate.Services;

public sealed class UiAlertService : IUiAlertService
{
    public void ShowError(string title, string message, string? details = null, Exception? exception = null)
    {
        Dispatcher.UIThread.Post(async () =>
        {
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
                return;

            var owner = desktop.MainWindow;
            if (owner is null) return;

            string? effectiveDetails = details ?? exception?.ToString();
            await owner.ShowMessageAsync(title, message, effectiveDetails);
        });
    }
}

using System;

namespace DGTranslate.Services;

public sealed class NoopUiAlertService : IUiAlertService
{
    public void ShowError(string title, string message, string? details = null, Exception? exception = null)
    {
    }
}

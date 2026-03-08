using System;

namespace DGTranslate.Services;

public interface IUiAlertService
{
    void ShowError(string title, string message, string? details = null, Exception? exception = null);
}

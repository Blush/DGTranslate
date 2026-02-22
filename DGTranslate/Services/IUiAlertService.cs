using System;

namespace DGTranslate.Services;

public interface IUiAlertService
{
    void ShowError(string title, string message, Exception? exception = null);
}

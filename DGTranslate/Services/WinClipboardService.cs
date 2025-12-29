using System.Threading.Tasks;
using Core;
using TextCopy;

namespace DGTranslate.Services;

public class WinClipboardService : IClipboardService
{
    private readonly IClipboard _clipboard = new Clipboard();

    public async Task<(bool ok, string? text, object? snapshot)> ReadTextAsync()
    {
        try
        {
            var text = await _clipboard.GetTextAsync();
            // В качестве snapshot сохраняем текущий текст, чтобы потом можно было его восстановить
            return (true, text, text);
        }
        catch
        {
            return (false, null, null);
        }
    }

    public async Task<bool> WriteTextAsync(string text)
    {
        try
        {
            await _clipboard.SetTextAsync(text);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task RestoreAsync(object? snapshot)
    {
        if (snapshot is string text)
        {
            await WriteTextAsync(text);
        }
    }
}
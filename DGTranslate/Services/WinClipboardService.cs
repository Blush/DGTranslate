using System.Threading.Tasks;
using Core;

namespace DGTranslate.Services;

public class WinClipboardService: IClipboardService
{
    public Task<(bool ok, string? text, object? snapshot)> ReadTextAsync()
    {
        return Task.FromResult<(bool ok, string? text, object? snapshot)>(
            (true, "test clipboard text", null));
    }

    public Task<bool> WriteTextAsync(string text)
    {
        return Task.FromResult(true);
    }

    public Task RestoreAsync(object? snapshot)
    {
        return Task.CompletedTask;
    }
}
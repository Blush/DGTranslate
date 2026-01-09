namespace Core;

// Юзкейс
public sealed class CaptureUseCase
{
    private readonly IClipboardService _clip;
    private readonly IInputService _input;

    public CaptureUseCase(IClipboardService clip, IInputService input) =>
        (_clip, _input) = (clip, input);

    public async Task<string?> RunAsync(CancellationToken ct)
    {
        // Сбрасываем модификаторы (например, Ctrl, который вызвал этот юзкейс)
        _input.SendReleaseModifiers();
        await Task.Delay(50, ct);

        var before = await _clip.ReadTextAsync();
        await _clip.WriteTextAsync(string.Empty);
        await Task.Delay(50, ct);
        
        _input.SendCtrlC();

        // Ожидаем появления текста в буфере обмена (до 400мс)
        string? capturedText = null;
        for (int i = 1; i <= 20; i++)
        {
            await Task.Delay(20, ct);
            var current = await _clip.ReadTextAsync();
            
            if (current.ok && !string.IsNullOrWhiteSpace(current.text))
            {
                capturedText = current.text;
                break;
            }
        }

        // Если текст не поймали, пробуем восстановить буфер и выходим
        if (string.IsNullOrWhiteSpace(capturedText))
        {
            if (before.snapshot is not null) await _clip.RestoreAsync(before.snapshot);
            return null;
        }

        // Восстанавливаем буфер перед возвратом результата
        if (before.snapshot is not null) 
        {
            await _clip.RestoreAsync(before.snapshot);
        }
        
        return capturedText;
    }
}
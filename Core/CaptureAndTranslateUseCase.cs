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
        var before = await _clip.ReadTextAsync();
        _input.SendCtrlC();

        // Ожидаем изменения текста в буфере обмена (до 50мс)
        string? capturedText = null;
        for (int i = 1; i <= 10; i++)
        {
            await Task.Delay(5, ct);
            var current = await _clip.ReadTextAsync();
            
            if (current.ok && !string.IsNullOrWhiteSpace(current.text) && current.text != before.text)
            {
                capturedText = current.text;
                break;
            }
        }

        // Если текст не изменился, пробуем взять то, что есть (возможно, скопировался тот же текст)
        if (capturedText == null)
        {
            var finalCheck = await _clip.ReadTextAsync();
            if (finalCheck.ok && !string.IsNullOrWhiteSpace(finalCheck.text))
            {
                capturedText = finalCheck.text;
            }
        }

        if (string.IsNullOrWhiteSpace(capturedText))
        {
            if (before.snapshot is not null) await _clip.RestoreAsync(before.snapshot);
            return null;
        }

        if (before.snapshot is not null) 
        {
            await _clip.RestoreAsync(before.snapshot);
        }
        
        return capturedText;
    }
}
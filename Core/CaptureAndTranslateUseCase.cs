namespace Core;

// Юзкейс
public sealed class CaptureAndTranslateUseCase
{
    private readonly IClipboardService _clip;
    private readonly IInputService _input;
    private readonly ITranslator _translator;

    public CaptureAndTranslateUseCase(IClipboardService clip, IInputService input, ITranslator translator) =>
        (_clip, _input, _translator) = (clip, input, translator);

    public async Task<(string original, string translated)?> RunAsync(string lang, CancellationToken ct)
    {
        var before = await _clip.ReadTextAsync();
        _input.SendCtrlC();

        // Ожидаем изменения текста в буфере обмена (до 500мс)
        string? capturedText = null;
        for (int i = 1; i <= 10; i++)
        {
            await Task.Delay(50, ct);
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

        var tr = await _translator.TranslateAsync(capturedText, lang, ct);
        
        if (before.snapshot is not null) 
        {
            await _clip.RestoreAsync(before.snapshot);
        }
        
        return (capturedText, tr);
    }
}
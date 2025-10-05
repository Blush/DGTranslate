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
        await Task.Delay(60, ct);
        var now = await _clip.ReadTextAsync();
        if (!now.ok || string.IsNullOrWhiteSpace(now.text))
        {
            if (before.snapshot is not null) await _clip.RestoreAsync(before.snapshot);
            return null;
        }
        var tr = await _translator.TranslateAsync(now.text!, lang, ct);
        if (before.snapshot is not null) await _clip.RestoreAsync(before.snapshot);
        return (now.text!, tr);
    }
}
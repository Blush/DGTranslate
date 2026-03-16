namespace Core;

// Use case
public sealed class CaptureUseCase
{
    private readonly IClipboardService _clip;
    private readonly IInputService _input;

    public CaptureUseCase(IClipboardService clip, IInputService input) =>
        (_clip, _input) = (clip, input);

    public async Task<string?> RunAsync(CancellationToken ct)
    {
        // Release modifiers (e.g., Ctrl that triggered this use case)
        _input.SendReleaseModifiers();
        await Task.Delay(20, ct);

        var beforeSnapshot = await _clip.CaptureSnapshotAsync();
        await _clip.WriteTextAsync(string.Empty);
        await Task.Delay(20, ct);
        
        _input.SendCtrlC();

        // Wait for text to appear in the clipboard (up to 400ms)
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

        // If no text was captured, try to restore the clipboard and exit
        if (string.IsNullOrWhiteSpace(capturedText))
        {
            if (beforeSnapshot is not null) await _clip.RestoreAsync(beforeSnapshot);
            return null;
        }

        // Restore clipboard before returning the result
        if (beforeSnapshot is not null) 
        {
            await _clip.RestoreAsync(beforeSnapshot);
        }
        
        return capturedText;
    }
}

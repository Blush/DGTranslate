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
        object? beforeSnapshot = null;
        try
        {
            // Release modifiers (e.g., Ctrl that triggered this use case)
            _input.SendReleaseModifiers();
            await Task.Delay(20, ct);

            beforeSnapshot = await _clip.CaptureSnapshotAsync();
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

            return string.IsNullOrWhiteSpace(capturedText) ? null : capturedText;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            if (beforeSnapshot is not null)
            {
                await _clip.RestoreAsync(beforeSnapshot);
            }
        }
    }
}

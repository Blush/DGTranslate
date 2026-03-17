using System.Threading;
using System.Threading.Tasks;

namespace Core;

public sealed class ConvertLayoutUseCase
{
    private readonly IClipboardService _clip;
    private readonly IInputService _input;
    private readonly IFocusService _focus;
    private readonly ILayoutConversionService _converter;
    private readonly KeyboardOptions _options;

    public ConvertLayoutUseCase(
        IClipboardService clip, 
        IInputService input, 
        IFocusService focus,
        ILayoutConversionService converter,
        KeyboardOptions options)
    {
        _clip = clip;
        _input = input;
        _focus = focus;
        _converter = converter;
        _options = options;
    }

    public async Task RunAsync(bool autoSelect, CancellationToken ct)
    {
        object? beforeSnapshot = null;
        string? temporaryOwnershipToken = null;

        try
        {
            // 1. Release modifiers and clear the clipboard
            _input.SendReleaseModifiers();
            await Task.Delay(50, ct);

            beforeSnapshot = await _clip.CaptureSnapshotAsync();
            await _clip.WriteTextAsync(string.Empty);
            await Task.Delay(20, ct);

            // 2. Select text (if needed) and copy
            if (autoSelect)
            {
                // Select everything from the start of the line to the current position
                _input.SendSelectToHome();
                await Task.Delay(50, ct);
            }

            _input.SendCtrlC();

            // 3. Wait for text to appear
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

            if (string.IsNullOrWhiteSpace(capturedText))
            {
                return;
            }

            // 4. Analyze and convert
            var fromLayout = _focus.GetActiveLayout();

            // Compare only the last 4 characters (Language ID) to avoid issues with full HKL
            bool isLeftLanguage = fromLayout.EndsWith(_options.LeftKeyLanguage.Substring(_options.LeftKeyLanguage.Length - 4), System.StringComparison.OrdinalIgnoreCase);
            var toLayout = isLeftLanguage ? _options.RightKeyLanguage : _options.LeftKeyLanguage;

            // 5. Replace text
            bool hasHtml = _clip.IsHtmlFormatAvailable();

            if (autoSelect && hasHtml)
            {
                // FORMATTED MODE (Facebook, etc.)
                // To avoid breaking links at the start of the line, we do not replace the whole line.
                // Instead, we delete only the last word and retype it.

                // 1. Cancel full-line selection (move caret to the end)
                _input.SendRight();
                await Task.Delay(50, ct);

                // 2. Determine what exactly to delete
                var context = GetLastWordContext(capturedText);
                if (context.HasValue)
                {
                    // Delete the full match length (word + optional trailing space)
                    _input.SendBackspace(context.Value.FullMatchLength);
                    await Task.Delay(50, ct);

                    // Convert only the word itself
                    string converted = _converter.Convert(context.Value.LastWord, fromLayout, toLayout);

                    // Type the converted word and restore the trailing space
                    _input.SendText(converted + context.Value.Suffix);
                }
            }
            else
            {
                // NORMAL MODE (Notepad and simple fields) or manual selection
                // Use the fast clipboard-based replacement method.

                string resultString;
                if (autoSelect)
                {
                    var context = GetLastWordContext(capturedText);
                    if (!context.HasValue)
                    {
                        return;
                    }

                    string converted = _converter.Convert(context.Value.LastWord, fromLayout, toLayout);
                    resultString = context.Value.Prefix + converted + context.Value.Suffix;
                }
                else
                {
                    resultString = _converter.Convert(capturedText, fromLayout, toLayout);
                }

                temporaryOwnershipToken = await _clip.WriteTemporaryTextAsync(resultString);
                if (string.IsNullOrWhiteSpace(temporaryOwnershipToken))
                {
                    // Degrade to direct typing when temporary clipboard write is unavailable.
                    temporaryOwnershipToken = null;
                    _input.SendText(resultString);
                }
                else
                {
                    await Task.Delay(50, ct);
                    _input.SendCtrlV();
                }
            }

            await Task.Delay(50, ct);

            // 6. Switch keyboard layout
            _focus.SwitchLanguage(toLayout);
        }
        finally
        {
            // 7. Restore clipboard
            if (beforeSnapshot is not null)
            {
                if (!string.IsNullOrWhiteSpace(temporaryOwnershipToken))
                {
                    await _clip.RestoreSnapshotIfOwnedAsync(beforeSnapshot, temporaryOwnershipToken);
                }
                else
                {
                    await _clip.RestoreAsync(beforeSnapshot);
                }
            }
        }
    }

    private record struct WordContext(string Prefix, string LastWord, string Suffix, int FullMatchLength);

    private static WordContext? GetLastWordContext(string text)
    {
        var lastWordMatch = System.Text.RegularExpressions.Regex.Match(text, @"(\S+)(\s)?$");
        if (!lastWordMatch.Success) return null;

        var prefix = text.Substring(0, lastWordMatch.Index);
        var lastWord = lastWordMatch.Groups[1].Value;
        var suffix = lastWordMatch.Groups[2].Value;

        return new WordContext(prefix, lastWord, suffix, lastWordMatch.Length);
    }
}

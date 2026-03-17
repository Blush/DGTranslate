using System.Threading;
using System.Threading.Tasks;

namespace Core;

public sealed class ConvertLayoutUseCase
{
    private const int InputSettleDelayMs = 30;
    private const int ClipboardPollDelayMs = 20;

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
            beforeSnapshot = await CaptureClipboardSnapshotAndCopySelectionAsync(autoSelect, ct);
            string? capturedText = await WaitForCapturedTextAsync(ct);
            if (string.IsNullOrWhiteSpace(capturedText))
            {
                return;
            }

            var fromLayout = _focus.GetActiveLayout();
            var toLayout = DetermineTargetLayout(fromLayout);
            bool hasHtml = _clip.IsHtmlFormatAvailable();

            if (autoSelect && hasHtml)
            {
                await ApplyFormattedReplacementAsync(capturedText, fromLayout, toLayout, ct);
            }
            else
            {
                var replacementText = BuildReplacementText(capturedText, fromLayout, toLayout, autoSelect);
                if (replacementText is null)
                {
                    return;
                }

                temporaryOwnershipToken = await ApplyPlainReplacementAsync(replacementText, ct);
            }

            await Task.Delay(InputSettleDelayMs, ct);
            _focus.SwitchLanguage(toLayout);
        }
        finally
        {
            await RestoreClipboardAsync(beforeSnapshot, temporaryOwnershipToken);
        }
    }

    private async Task<object?> CaptureClipboardSnapshotAndCopySelectionAsync(bool autoSelect, CancellationToken ct)
    {
        _input.SendReleaseModifiers();
        await Task.Delay(InputSettleDelayMs, ct);

        var beforeSnapshot = await _clip.CaptureSnapshotAsync();
        await _clip.WriteTextAsync(string.Empty);
        await Task.Delay(ClipboardPollDelayMs, ct);

        if (autoSelect)
        {
            _input.SendSelectToHome();
            await Task.Delay(InputSettleDelayMs, ct);
        }

        _input.SendCtrlC();
        return beforeSnapshot;
    }

    private async Task<string?> WaitForCapturedTextAsync(CancellationToken ct)
    {
        for (int i = 1; i <= 20; i++)
        {
            await Task.Delay(ClipboardPollDelayMs, ct);
            var current = await _clip.ReadTextAsync();
            if (current.ok && !string.IsNullOrWhiteSpace(current.text))
            {
                return current.text;
            }
        }

        return null;
    }

    private string DetermineTargetLayout(string fromLayout)
    {
        bool isLeftLanguage = fromLayout.EndsWith(
            _options.LeftKeyLanguage.Substring(_options.LeftKeyLanguage.Length - 4),
            System.StringComparison.OrdinalIgnoreCase);
        return isLeftLanguage ? _options.RightKeyLanguage : _options.LeftKeyLanguage;
    }

    private async Task ApplyFormattedReplacementAsync(string capturedText, string fromLayout, string toLayout, CancellationToken ct)
    {
        _input.SendRight();
        await Task.Delay(InputSettleDelayMs, ct);

        var context = GetLastWordContext(capturedText);
        if (!context.HasValue)
        {
            return;
        }

        _input.SendBackspace(context.Value.FullMatchLength);
        await Task.Delay(InputSettleDelayMs, ct);

        string converted = _converter.Convert(context.Value.LastWord, fromLayout, toLayout);
        _input.SendText(converted + context.Value.Suffix);
    }

    private string? BuildReplacementText(string capturedText, string fromLayout, string toLayout, bool autoSelect)
    {
        if (!autoSelect)
        {
            return _converter.Convert(capturedText, fromLayout, toLayout);
        }

        var context = GetLastWordContext(capturedText);
        if (!context.HasValue)
        {
            return null;
        }

        string converted = _converter.Convert(context.Value.LastWord, fromLayout, toLayout);
        return context.Value.Prefix + converted + context.Value.Suffix;
    }

    private async Task<string?> ApplyPlainReplacementAsync(string replacementText, CancellationToken ct)
    {
        var temporaryOwnershipToken = await _clip.WriteTemporaryTextAsync(replacementText);
        if (string.IsNullOrWhiteSpace(temporaryOwnershipToken))
        {
            _input.SendText(replacementText);
            return null;
        }

        await Task.Delay(InputSettleDelayMs, ct);
        _input.SendCtrlV();
        return temporaryOwnershipToken;
    }

    private async Task RestoreClipboardAsync(object? beforeSnapshot, string? temporaryOwnershipToken)
    {
        if (beforeSnapshot is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(temporaryOwnershipToken))
        {
            await _clip.RestoreSnapshotIfOwnedAsync(beforeSnapshot, temporaryOwnershipToken);
            return;
        }

        await _clip.RestoreAsync(beforeSnapshot);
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

using System;
using System.Threading;
using System.Threading.Tasks;
using Core;
using DeepL;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace DGTranslate.Services;

public class WinTranslator : Core.ITranslator
{
    private readonly Core.TranslatorOptions _options;
    private readonly ILogger<WinTranslator> _logger;

    public WinTranslator(IOptions<Core.TranslatorOptions> options, ILogger<WinTranslator> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<TranslationResult> TranslateAsync(string text, string fromLang, string toLang, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(_options.ApiKey))
        {
            _logger.LogError("API Key is missing in configuration");
            return new TranslationResult("[Error: API Key is missing in configuration]", null);
        }

        try
        {
            using var client = new DeepLClient(_options.ApiKey);

            // If fromLang is "auto", pass null to DeepL
            string? source = (string.Equals(fromLang, "auto", StringComparison.OrdinalIgnoreCase) ||
                              string.IsNullOrEmpty(fromLang))
                ? null
                : NormalizeSourceLanguage(fromLang);

            var translatedText = await client.TranslateTextAsync(
                text,
                source,
                toLang,
                cancellationToken: ct);

            return new TranslationResult(translatedText.Text, translatedText.DetectedSourceLanguageCode);
        }
        catch (TaskCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DeepL translation failed. From {FromLang} to {ToLang}. TextLength={TextLength}",
                fromLang, toLang, text?.Length ?? 0);
            return new TranslationResult($"[DeepL Error: {ex.Message}]", null);
        }
    }

    private string NormalizeSourceLanguage(string code)
    {
        // DeepL API: source_lang does not support regional variants for some languages
        // EN-US/EN-GB -> EN, PT-BR/PT-PT -> PT
        if (code.StartsWith("EN-", StringComparison.OrdinalIgnoreCase)) return "EN";
        if (code.StartsWith("PT-", StringComparison.OrdinalIgnoreCase)) return "PT";
        return code;
    }
}

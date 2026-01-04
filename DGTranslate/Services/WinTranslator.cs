using System;
using System.Threading;
using System.Threading.Tasks;
using Core;
using DeepL;
using Microsoft.Extensions.Options;

namespace DGTranslate.Services;

public class WinTranslator : Core.ITranslator
{
    private readonly Core.TranslatorOptions _options;

    public WinTranslator(IOptions<Core.TranslatorOptions> options)
    {
        _options = options.Value;
    }

    public async Task<string> TranslateAsync(string text, string fromLang, string toLang, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(_options.ApiKey))
        {
            return "[Error: API Key is missing in configuration]";
        }

        try
        {
            using var client = new DeepLClient(_options.ApiKey);
            
            // Если fromLang "auto", передаем null в DeepL
            string? source = (string.Equals(fromLang, "auto", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(fromLang)) 
                ? null 
                : NormalizeSourceLanguage(fromLang);

            var translatedText = await client.TranslateTextAsync(
                text,
                source,
                toLang,
                cancellationToken: ct);

            return translatedText.Text;
        }
        catch (Exception ex)
        {
            return $"[DeepL Error: {ex.Message}]";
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
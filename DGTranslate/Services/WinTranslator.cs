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

    public async Task<string> TranslateAsync(string text, string toLang, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(_options.ApiKey))
        {
            return "[Error: API Key is missing in configuration]";
        }

        try
        {
            // Используем DeepLClient для перевода
            // toLang в App.axaml.cs передается как "ru"
            using var client = new DeepLClient(_options.ApiKey);
            
            // Маппинг языка (в простом варианте)
            // DeepL использует LanguageCode.Russian или "ru"
            var translatedText = await client.TranslateTextAsync(
                text,
                null,
                toLang,
                cancellationToken: ct);

            return translatedText.Text;
        }
        catch (Exception ex)
        {
            return $"[DeepL Error: {ex.Message}]";
        }
    }
}
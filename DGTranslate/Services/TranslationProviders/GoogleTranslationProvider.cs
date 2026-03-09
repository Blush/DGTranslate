using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Core;
using Microsoft.Extensions.Logging;

namespace DGTranslate.Services.TranslationProviders;

public sealed class GoogleTranslationProvider : TranslationProviderBase
{
    private static readonly HttpClient Http = new();

    public GoogleTranslationProvider(TranslationProviderOptions options, ILogger<GoogleTranslationProvider> logger)
        : base(options, logger)
    {
    }

    public override async Task<TranslationResult> TranslateAsync(string text, string fromLang, string toLang, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(Options.Url))
        {
            return new TranslationResult("[Error: Google provider URL is missing in configuration]", null);
        }

        try
        {
            var source = string.IsNullOrWhiteSpace(fromLang) ? "auto" : fromLang;
            var requestUrl = BuildRequestUrl(Options.Url, source, toLang, text);

            using var response = await Http.GetAsync(requestUrl, ct);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);
            var result = ParseTranslation(json);
            return result;
        }
        catch (TaskCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Google translation failed. From {FromLang} to {ToLang}. TextLength={TextLength}",
                fromLang, toLang, text?.Length ?? 0);
            return new TranslationResult($"[Google Error: {ex.Message}]", null);
        }
    }

    private static string BuildRequestUrl(string baseUrl, string fromLang, string toLang, string text)
    {
        var separator = baseUrl.Contains('?') ? "&" : "?";
        var query = new StringBuilder();
        query.Append("sl=").Append(Uri.EscapeDataString(fromLang));
        query.Append("&tl=").Append(Uri.EscapeDataString(toLang));
        query.Append("&dt=t");
        query.Append("&q=").Append(Uri.EscapeDataString(text ?? string.Empty));
        return baseUrl + separator + query;
    }

    private static TranslationResult ParseTranslation(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
        {
            return new TranslationResult("[Google Error: Unexpected response format]", null);
        }

        var sentences = root[0];
        if (sentences.ValueKind != JsonValueKind.Array)
        {
            return new TranslationResult("[Google Error: Unexpected response format]", null);
        }

        var sb = new StringBuilder();
        foreach (var sentence in sentences.EnumerateArray())
        {
            if (sentence.ValueKind != JsonValueKind.Array || sentence.GetArrayLength() == 0) continue;
            var translated = sentence[0].GetString();
            if (!string.IsNullOrEmpty(translated)) sb.Append(translated);
        }

        string? detected = null;
        if (root.GetArrayLength() > 2 && root[2].ValueKind == JsonValueKind.String)
        {
            detected = root[2].GetString();
        }

        return new TranslationResult(sb.ToString(), detected);
    }
}

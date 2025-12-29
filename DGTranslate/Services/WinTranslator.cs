using System.Threading;
using System.Threading.Tasks;
using Core;
using Microsoft.Extensions.Options;

namespace DGTranslate.Services;

public class WinTranslator: ITranslator
{
    private readonly TranslatorOptions _options;

    public WinTranslator(IOptions<TranslatorOptions> options)
    {
        _options = options.Value;
    }

    public Task<string> TranslateAsync(string text, string toLang, CancellationToken ct)
    {
        return Task.FromResult($"[Key: {_options.ApiKey}] Translated test: {text}");
    }
}
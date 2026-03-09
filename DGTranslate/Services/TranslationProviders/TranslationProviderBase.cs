using System.Threading;
using System.Threading.Tasks;
using Core;
using Microsoft.Extensions.Logging;

namespace DGTranslate.Services.TranslationProviders;

public abstract class TranslationProviderBase
{
    protected TranslationProviderBase(TranslationProviderOptions options, ILogger logger)
    {
        Options = options;
        Logger = logger;
    }

    protected TranslationProviderOptions Options { get; }
    protected ILogger Logger { get; }

    public abstract Task<TranslationResult> TranslateAsync(string text, string fromLang, string toLang, CancellationToken ct);
}

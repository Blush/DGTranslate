using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core;
using DGTranslate.Services.TranslationProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DGTranslate.Services;

public class WinTranslator : Core.ITranslator
{
    private readonly TranslatorOptions _options;
    private readonly ILogger<WinTranslator> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly TranslationProviderBase? _provider = null;

    public WinTranslator(IOptions<TranslatorOptions> options, ILogger<WinTranslator> logger, ILoggerFactory loggerFactory)
    {
        _options = options.Value;
        _logger = logger;
        _loggerFactory = loggerFactory;
        
        var providerOptions = ResolveProviderOptions(_options);
        if (providerOptions != null)
        {
            _provider = CreateProvider(providerOptions);
        }
    }

    public async Task<TranslationResult?> TranslateAsync(string text, string fromLang, string toLang, CancellationToken ct)
    {
        if (_provider == null)
        {
            return new TranslationResult("[Error: Translation provider is not configured]", null);
        }
        return await _provider.TranslateAsync(text, fromLang, toLang, ct);
    }

    private TranslationProviderOptions? ResolveProviderOptions(TranslatorOptions options)
    {
        if (options?.Providers == null || options.Providers.Count == 0)
        {
            _logger.LogError("No translation providers configured.");
            return null;
        }

        var providerName = options.DefaultProviderName?.Trim();
        if (string.IsNullOrEmpty(providerName))
        {
            _logger.LogError("Default translation provider name is not set.");
            return null;
        }

        var provider = options.Providers.FirstOrDefault(p =>
            string.Equals(p.Name, providerName, StringComparison.OrdinalIgnoreCase));

        if (provider == null)
        {
            _logger.LogError("Translation provider '{ProviderName}' not found in configuration.", providerName);
        }

        return provider;
    }
    
    private TranslationProviderBase CreateProvider(TranslationProviderOptions options)
    {
        var name = options.Name?.Trim() ?? string.Empty;
        if (name.Equals("deepl", StringComparison.OrdinalIgnoreCase))
        {
            return new DeeplTranslationProvider(options, _loggerFactory.CreateLogger<DeeplTranslationProvider>());
        }
        if (name.Equals("google", StringComparison.OrdinalIgnoreCase))
        {
            return new GoogleTranslationProvider(options, _loggerFactory.CreateLogger<GoogleTranslationProvider>());
        }

        _logger.LogError("Translation provider '{ProviderName}' is not supported.", options.Name);
        return new DeeplTranslationProvider(options, _loggerFactory.CreateLogger<DeeplTranslationProvider>());
    }
}

using System.Collections.Generic;

namespace Core;

public class TranslatorOptions
{
    public string DefaultProviderName { get; set; } = "deepl";
    public List<TranslationProviderOptions> Providers { get; set; } = new();
}

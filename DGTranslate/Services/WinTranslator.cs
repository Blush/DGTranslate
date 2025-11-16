using System.Threading;
using System.Threading.Tasks;
using Core;

namespace DGTranslate.Services;

public class WinTranslator: ITranslator
{
    public Task<string> TranslateAsync(string text, string toLang, CancellationToken ct)
    {
        return Task.FromResult("Translated test: " + text);
    }
}
using System.Threading;
using System.Threading.Tasks;
using Core;

namespace DGTranslate.Services;

public interface IAppSettingsStore
{
    Task UpdateSectionAsync<T>(string sectionName, T value, CancellationToken ct = default);
    Task UpdateKeyboardOptionsAsync(KeyboardOptions options, CancellationToken ct = default);
}

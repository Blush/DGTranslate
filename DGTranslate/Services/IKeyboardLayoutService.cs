using System.Collections.Generic;

namespace DGTranslate.Services;

public interface IKeyboardLayoutService
{
    IReadOnlyList<KeyboardLayoutItem> GetInstalledLayouts();
}

public sealed record KeyboardLayoutItem(string Code, string Display)
{
    public override string ToString() => Display;
}

using Avalonia;

namespace DGTranslate.Resources;

public static class AppResources
{
    public static string GetString(string key, string? fallback = null)
    {
        if (Application.Current?.Resources.TryGetResource(key, null, out var value) == true)
        {
            if (value is string s) return s;
        }

        return fallback ?? key;
    }
}

using System.Collections.Generic;
using System.Text;

namespace Core;

public interface ILayoutConversionService
{
    string Convert(string text, string fromLayout, string toLayout);
}

public class LayoutConversionService : ILayoutConversionService
{
    private readonly ILayoutProvider _layoutProvider;

    public LayoutConversionService(ILayoutProvider layoutProvider)
    {
        _layoutProvider = layoutProvider;
    }

    public string Convert(string text, string fromLayout, string toLayout)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var fromMap = _layoutProvider.GetLayoutMap(fromLayout);
        var toMap = _layoutProvider.GetLayoutMap(toLayout);

        // We need a direct mapping from one layout to another.
        // Since both maps are built relative to the US layout (Key -> Char),
        // we can use US characters as an intermediate step.
        
        // Build a reverse map for the source layout (Char -> US Key)
        var reverseFromMap = new Dictionary<char, char>();
        foreach (var pair in fromMap)
        {
            if (!reverseFromMap.ContainsKey(pair.Value))
                reverseFromMap[pair.Value] = pair.Key;
        }

        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (reverseFromMap.TryGetValue(c, out char usKey))
            {
                if (toMap.TryGetValue(usKey, out char targetChar))
                {
                    sb.Append(targetChar);
                    continue;
                }
            }
            sb.Append(c);
        }

        return sb.ToString();
    }
}

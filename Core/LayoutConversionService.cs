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

        // Нам нужно создать прямой маппинг из одной раскладки в другую.
        // Поскольку обе карты строятся относительно US раскладки (Key -> Char),
        // мы можем использовать US символы как промежуточное звено.
        
        // Создаем обратную карту для исходной раскладки (Char -> US Key)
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

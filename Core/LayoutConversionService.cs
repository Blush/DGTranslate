using System.Collections.Generic;
using System.Text;

namespace Core;

public interface ILayoutConversionService
{
    string Convert(string text, string fromLayout, string toLayout);
}

public class LayoutConversionService : ILayoutConversionService
{
    // Упрощенный маппинг. В реальности HKL может быть много.
    // Но по условию у нас две раскладки в настройках.
    private const string EnLayout = "00000409";
    private const string RuLayout = "00000419";

    private static readonly Dictionary<char, char> EnToRu = new()
    {
        {'q', 'й'}, {'w', 'ц'}, {'e', 'у'}, {'r', 'к'}, {'t', 'е'}, {'y', 'н'}, {'u', 'г'}, {'i', 'ш'}, {'o', 'щ'}, {'p', 'з'}, {'[', 'х'}, {']', 'ъ'},
        {'a', 'ф'}, {'s', 'ы'}, {'d', 'в'}, {'f', 'а'}, {'g', 'п'}, {'h', 'р'}, {'j', 'о'}, {'k', 'л'}, {'l', 'д'}, {';', 'ж'}, {'\'', 'э'},
        {'z', 'я'}, {'x', 'ч'}, {'c', 'с'}, {'v', 'м'}, {'b', 'и'}, {'n', 'т'}, {'m', 'ь'}, {',', 'б'}, {'.', 'ю'}, {'/', '.'}, {'`', 'ё'},
        {'Q', 'Й'}, {'W', 'Ц'}, {'E', 'У'}, {'R', 'К'}, {'T', 'Е'}, {'Y', 'Н'}, {'U', 'Г'}, {'I', 'Ш'}, {'O', 'Щ'}, {'P', 'З'}, {'{', 'Х'}, {'}', 'Ъ'},
        {'A', 'Ф'}, {'S', 'Ы'}, {'D', 'В'}, {'F', 'А'}, {'G', 'П'}, {'H', 'Р'}, {'J', 'О'}, {'K', 'Л'}, {'L', 'Д'}, {':', 'Ж'}, {'"', 'Э'},
        {'Z', 'Я'}, {'X', 'Ч'}, {'C', 'С'}, {'V', 'М'}, {'B', 'И'}, {'N', 'Т'}, {'M', 'Ь'}, {'<', 'Б'}, {'>', 'Ю'}, {'?', ','}, {'~', 'Ё'},
        {'&', '?'}, {'@', '"'}, {'#', '№'}, {'$', ';'}, {'^', ':'}
    };

    private static readonly Dictionary<char, char> RuToEn;

    static LayoutConversionService()
    {
        RuToEn = new Dictionary<char, char>();
        foreach (var pair in EnToRu)
        {
            if (!RuToEn.ContainsKey(pair.Value))
                RuToEn.Add(pair.Value, pair.Key);
        }
    }

    public string Convert(string text, string fromLayout, string toLayout)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var sb = new StringBuilder(text.Length);
        
        // Определяем направление перевода. 
        // Если fromLayout - русский, используем RuToEn. Иначе EnToRu.
        bool isFromRu = fromLayout.EndsWith("0419"); 
        var map = isFromRu ? RuToEn : EnToRu;

        foreach (char c in text)
        {
            if (map.TryGetValue(c, out char converted))
            {
                sb.Append(converted);
            }
            else
            {
                sb.Append(c);
            }
        }

        var result = sb.ToString();
        string hex = string.Join(" ", result.Select(c => $"{(int)c:X4}"));
        System.Console.WriteLine($"[DEBUG_LOG] LayoutConversionService: Converted '{text}' to '{result}' (HEX: {hex})");
        return result;
    }
}

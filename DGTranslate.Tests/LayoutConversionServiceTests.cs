using System.Collections.Generic;
using NUnit.Framework;
using Core;

namespace DGTranslate.Tests;

[TestFixture]
public class LayoutConversionServiceTests
{
    private LayoutConversionService _service;
    private const string EnLayout = "00000409";
    private const string RuLayout = "00000419";

    private class FakeLayoutProvider : ILayoutProvider
    {
        private readonly Dictionary<char, char> _enMap = new()
        {
            {'q', 'q'}, {'w', 'w'}, {'e', 'e'}, {'r', 'r'}, {'t', 't'}, {'y', 'y'}, {'u', 'u'}, {'i', 'i'}, {'o', 'o'}, {'p', 'p'}, {'[', '['}, {']', ']'},
            {'a', 'a'}, {'s', 's'}, {'d', 'd'}, {'f', 'f'}, {'g', 'g'}, {'h', 'h'}, {'j', 'j'}, {'k', 'k'}, {'l', 'l'}, {';', ';'}, {'\'', '\''},
            {'z', 'z'}, {'x', 'x'}, {'c', 'c'}, {'v', 'v'}, {'b', 'b'}, {'n', 'n'}, {'m', 'm'}, {',', ','}, {'.', '.'}, {'/', '/'}, {'`', '`'},
            {'Q', 'Q'}, {'W', 'W'}, {'E', 'E'}, {'R', 'R'}, {'T', 'T'}, {'Y', 'Y'}, {'U', 'U'}, {'I', 'I'}, {'O', 'O'}, {'P', 'P'}, {'{', '{'}, {'}', '}'},
            {'A', 'A'}, {'S', 'S'}, {'D', 'D'}, {'F', 'F'}, {'G', 'G'}, {'H', 'H'}, {'J', 'J'}, {'K', 'K'}, {'L', 'L'}, {':', ':'}, {'"', '"'},
            {'Z', 'Z'}, {'X', 'X'}, {'C', 'C'}, {'V', 'V'}, {'B', 'B'}, {'N', 'N'}, {'M', 'M'}, {'<', '<'}, {'>', '>'}, {'?', '?'}, {'~', '~'},
            {'#', '#'}
        };

        private readonly Dictionary<char, char> _ruMap = new()
        {
            {'q', 'й'}, {'w', 'ц'}, {'e', 'у'}, {'r', 'к'}, {'t', 'е'}, {'y', 'н'}, {'u', 'г'}, {'i', 'ш'}, {'o', 'щ'}, {'p', 'з'}, {'[', 'х'}, {']', 'ъ'},
            {'a', 'ф'}, {'s', 'ы'}, {'d', 'в'}, {'f', 'а'}, {'g', 'п'}, {'h', 'р'}, {'j', 'о'}, {'k', 'л'}, {'l', 'д'}, {';', 'ж'}, {'\'', 'э'},
            {'z', 'я'}, {'x', 'ч'}, {'c', 'с'}, {'v', 'м'}, {'b', 'и'}, {'n', 'т'}, {'m', 'ь'}, {',', 'б'}, {'.', 'ю'}, {'/', '.'}, {'`', 'ё'},
            {'Q', 'Й'}, {'W', 'Ц'}, {'E', 'У'}, {'R', 'К'}, {'T', 'Е'}, {'Y', 'Н'}, {'U', 'Г'}, {'I', 'Ш'}, {'O', 'Щ'}, {'P', 'З'}, {'{', 'Х'}, {'}', 'Ъ'},
            {'A', 'Ф'}, {'S', 'Ы'}, {'D', 'В'}, {'F', 'А'}, {'G', 'П'}, {'H', 'Р'}, {'J', 'О'}, {'K', 'Л'}, {'L', 'Д'}, {':', 'Ж'}, {'"', 'Э'},
            {'Z', 'Я'}, {'X', 'Ч'}, {'C', 'С'}, {'V', 'М'}, {'B', 'И'}, {'N', 'Т'}, {'M', 'Ь'}, {'<', 'Б'}, {'>', 'Ю'}, {'?', ','}, {'~', 'Ё'},
            {'#', '№'}
        };

        public IReadOnlyDictionary<char, char> GetLayoutMap(string hkl)
        {
            if (hkl.EndsWith("0419")) return _ruMap;
            return _enMap;
        }
    }

    [SetUp]
    public void SetUp()
    {
        _service = new LayoutConversionService(new FakeLayoutProvider());
    }

    [TestCase("ghbdtn", EnLayout, RuLayout, "привет")]
    [TestCase("Ghbdtn", EnLayout, RuLayout, "Привет")]
    [TestCase("прювет", RuLayout, EnLayout, "gh.dtn")]
    [TestCase("ыуф", RuLayout, EnLayout, "sea")]
    [TestCase("Rjvgm/nth", EnLayout, RuLayout, "Компь.тер")]
    [TestCase("ghbdtn ", EnLayout, RuLayout, "привет ")]
    [TestCase("ghbdtn  ", EnLayout, RuLayout, "привет  ")]
    [TestCase("!", EnLayout, RuLayout, "!")] // Символ без маппинга
    [TestCase(" ", EnLayout, RuLayout, " ")]
    [TestCase("", EnLayout, RuLayout, "")]
    public void Convert_ReturnsCorrectResult(string input, string from, string to, string expected)
    {
        // Act
        var result = _service.Convert(input, from, to);

        // Assert
        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void Convert_RuToEn_SpecialSymbols()
    {
        // Act
        var result = _service.Convert("№", RuLayout, EnLayout);

        // Assert
        Assert.That(result, Is.EqualTo("#"));
    }

    [Test]
    public void Convert_EnToRu_SpecialSymbols()
    {
        // Act
        var result = _service.Convert("#", EnLayout, RuLayout);

        // Assert
        Assert.That(result, Is.EqualTo("№"));
    }

    [Test]
    public void Convert_MixedText_OnlyMappedCharsAreConverted()
    {
        // Act
        var result = _service.Convert("ghbdtn 123!", EnLayout, RuLayout);

        // Assert
        Assert.That(result, Is.EqualTo("привет 123!"));
    }

    [Test]
    public void Convert_HandlingDifferentLayoutFormats()
    {
        // Проверка того, что сервис корректно обрабатывает полные HKL (например, с префиксом F001)
        var fullRuLayout = "F0010419";
        
        // Act
        var result = _service.Convert("ghbdtn", EnLayout, fullRuLayout);

        // Assert
        // Логика внутри сервиса использует EndsWith("0419"), поэтому должно работать
        Assert.That(result, Is.EqualTo("привет"));
    }
}

using NUnit.Framework;
using Core;

namespace DGTranslate.Tests;

[TestFixture]
public class LayoutConversionServiceTests
{
    private LayoutConversionService _service;
    private const string EnLayout = "00000409";
    private const string RuLayout = "00000419";

    [SetUp]
    public void SetUp()
    {
        _service = new LayoutConversionService();
    }

    [TestCase("ghbdtn", EnLayout, RuLayout, "привет")]
    [TestCase("Ghbdtn", EnLayout, RuLayout, "Привет")]
    [TestCase("прювет", RuLayout, EnLayout, "gh.dtn")]
    [TestCase("Rjvgm/nth", EnLayout, RuLayout, "Компь.тер")]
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

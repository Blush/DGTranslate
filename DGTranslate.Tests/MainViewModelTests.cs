using Moq;
using NUnit.Framework;
using DGTranslate.ViewModels;
using Core;
using DGTranslate.Models;
using System.Collections.Generic;
using System.Linq;

namespace DGTranslate.Tests;

[TestFixture]
public class MainViewModelTests
{
    private Mock<ITranslator> _translatorMock;
    private Mock<ILanguageService> _languageServiceMock;
    private MainViewModel _viewModel;

    [SetUp]
    public void SetUp()
    {
        _translatorMock = new Mock<ITranslator>();
        _languageServiceMock = new Mock<ILanguageService>();
        _languageServiceMock.Setup(l => l.GetPairs()).Returns(new List<LanguagePair>());
        
        _viewModel = new MainViewModel(_translatorMock.Object, _languageServiceMock.Object);
    }

    [Test]
    public void SwapLanguages_SwapsSourceAndTarget()
    {
        // Arrange
        _viewModel.SelectedLangFrom = _viewModel.LanguagesFrom.FirstOrDefault(l => l.Code == "EN-US");
        _viewModel.SelectedLangTo = _viewModel.LanguagesTo.FirstOrDefault(l => l.Code == "RU");
        _viewModel.OriginalText = "Hello";
        _viewModel.TranslatedText = "Привет";

        // Act
        _viewModel.SwapLanguages();

        // Assert
        Assert.That(_viewModel.SelectedLangFrom?.Code, Is.EqualTo("RU"));
        Assert.That(_viewModel.SelectedLangTo?.Code, Is.EqualTo("EN-US"));
        Assert.That(_viewModel.OriginalText, Is.EqualTo("Привет"));
        Assert.That(_viewModel.TranslatedText, Is.EqualTo("Hello"));
    }

    [Test]
    public void SelectingSameLanguage_TriggersSwap()
    {
        // Arrange
        _viewModel.SelectedLangFrom = _viewModel.LanguagesFrom.FirstOrDefault(l => l.Code == "EN-US");
        _viewModel.SelectedLangTo = _viewModel.LanguagesTo.FirstOrDefault(l => l.Code == "RU");
        _viewModel.OriginalText = "Hello";
        _viewModel.TranslatedText = "Привет";

        // Act - попытка поставить RU в источник, когда RU уже в цели
        _viewModel.SelectedLangFrom = _viewModel.LanguagesFrom.FirstOrDefault(l => l.Code == "RU");

        // Assert - должен произойти автоматический своп
        Assert.That(_viewModel.SelectedLangFrom?.Code, Is.EqualTo("RU"));
        Assert.That(_viewModel.SelectedLangTo?.Code, Is.EqualTo("EN-US"));
        Assert.That(_viewModel.OriginalText, Is.EqualTo("Привет"));
        Assert.That(_viewModel.TranslatedText, Is.EqualTo("Hello"));
    }
}

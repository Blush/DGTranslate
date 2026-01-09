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

    [Test]
    public void ToggleFavorite_UpdatesLanguageServiceAndLists()
    {
        // Arrange
        // Настраиваем мок так, чтобы пара EN-US - RU уже была в избранном.
        var pair = new LanguagePair("EN-US", "RU");
        _languageServiceMock.Setup(l => l.GetPairs()).Returns(new List<LanguagePair> { pair });
        
        var vm = new MainViewModel(_translatorMock.Object, _languageServiceMock.Object);
        
        // Убеждаемся, что языки установились
        Assert.That(vm.SelectedLangFrom?.Code, Is.EqualTo("EN-US"));
        Assert.That(vm.SelectedLangTo?.Code, Is.EqualTo("RU"));
        Assert.That(vm.IsFavorite, Is.True);

        // Act
        vm.ToggleFavorite();

        // Assert
        _languageServiceMock.Verify(l => l.AddPair(It.Is<LanguagePair>(p => p.Source == "EN-US" && p.Target == "RU")), Times.Once);
    }

    [Test]
    public void SelectingLangPair_UpdatesSelectedLanguages()
    {
        // Arrange
        var pair = new LanguagePair("DE", "FR");
        _languageServiceMock.Setup(l => l.GetPairs()).Returns(new List<LanguagePair> { pair });
        
        // В VM при UpdateLanguageLists:
        // var favoritePairs = _languageService.GetPairs();
        // ...
        // UpdateLangPairsList(null); <-- Внутри Init или других мест
        
        // Попробуем просто создать новую VM уже с настроенным моком
        var vm = new MainViewModel(_translatorMock.Object, _languageServiceMock.Object);

        // Ищем элемент в LanguagePairs.
        var pairItem = vm.LanguagePairs.FirstOrDefault(p => p.Pair != null && p.Pair.Source == "DE" && p.Pair.Target == "FR");
        Assert.That(pairItem, Is.Not.Null, "Pair item with DE-FR should be present in LanguagePairs");

        // Act
        vm.SelectedLangPair = pairItem;

        // Assert
        Assert.That(vm.SelectedLangFrom?.Code, Is.EqualTo("DE"));
        Assert.That(vm.SelectedLangTo?.Code, Is.EqualTo("FR"));
    }
}

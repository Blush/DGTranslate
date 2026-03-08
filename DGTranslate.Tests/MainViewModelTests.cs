using Moq;
using NUnit.Framework;
using DGTranslate.ViewModels;
using Core;
using DGTranslate.Services;
using System.Collections.Generic;
using System.Linq;

namespace DGTranslate.Tests;

[TestFixture]
public class MainViewModelTests
{
    private Mock<ITranslator> _translatorMock;
    private Mock<ILanguageService> _languageServiceMock;
    private Mock<IUiAlertService> _alertServiceMock;
    private Mock<IUiLocalizationService> _uiLocalizationMock;
    private MainViewModel _viewModel;

    [SetUp]
    public void SetUp()
    {
        _translatorMock = new Mock<ITranslator>();
        _languageServiceMock = new Mock<ILanguageService>();
        _alertServiceMock = new Mock<IUiAlertService>();
        _uiLocalizationMock = new Mock<IUiLocalizationService>();
        _languageServiceMock.Setup(l => l.GetPairs()).Returns(new List<LanguagePair>());
        
        _viewModel = new MainViewModel(
            _translatorMock.Object,
            _languageServiceMock.Object,
            _alertServiceMock.Object,
            _uiLocalizationMock.Object);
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

        // Act - try to set RU as source when RU is already the target
        _viewModel.SelectedLangFrom = _viewModel.LanguagesFrom.FirstOrDefault(l => l.Code == "RU");

        // Assert - an automatic swap should occur
        Assert.That(_viewModel.SelectedLangFrom?.Code, Is.EqualTo("RU"));
        Assert.That(_viewModel.SelectedLangTo?.Code, Is.EqualTo("EN-US"));
        Assert.That(_viewModel.OriginalText, Is.EqualTo("Привет"));
        Assert.That(_viewModel.TranslatedText, Is.EqualTo("Hello"));
    }

    [Test]
    public void ToggleFavorite_UpdatesLanguageServiceAndLists()
    {
        // Arrange
        // Configure the mock so EN-US - RU is already in favorites.
        var pair = new LanguagePair("EN-US", "RU");
        _languageServiceMock.Setup(l => l.GetPairs()).Returns(new List<LanguagePair> { pair });
        
        var vm = new MainViewModel(
            _translatorMock.Object,
            _languageServiceMock.Object,
            _alertServiceMock.Object,
            _uiLocalizationMock.Object);
        
        // Ensure that the languages are set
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
        
        // In VM during UpdateLanguageLists:
        // var favoritePairs = _languageService.GetPairs();
        // ...
        // UpdateLangPairsList(null); <-- Inside Init or other places
        
        // Try creating a new VM with the configured mock
        var vm = new MainViewModel(
            _translatorMock.Object,
            _languageServiceMock.Object,
            _alertServiceMock.Object,
            _uiLocalizationMock.Object);

        // Find the item in LanguagePairs.
        var pairItem = vm.LanguagePairs.FirstOrDefault(p => p.Pair is { Source: "DE", Target: "FR" });
        Assert.That(pairItem, Is.Not.Null, "Pair item with DE-FR should be present in LanguagePairs");

        // Act
        vm.SelectedLangPair = pairItem;

        // Assert
        Assert.That(vm.SelectedLangFrom?.Code, Is.EqualTo("DE"));
        Assert.That(vm.SelectedLangTo?.Code, Is.EqualTo("FR"));
    }
}

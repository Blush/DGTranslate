using System.Collections.Generic;
using System.Threading.Tasks;
using Core;
using DGTranslate.Services;
using DGTranslate.ViewModels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;
using Moq;
using NUnit.Framework;

namespace DGTranslate.Tests;

#nullable enable
[TestFixture]
public class AlertBehaviorTests
{
    [Test]
    public async Task TranslationError_ShowsAlert_WhenTriggeredByTextChange()
    {
        var translator = new Mock<ITranslator>();
        translator.Setup(t => t.TranslateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync(new TranslationResult("[DeepL Error: test]", null));

        var languageService = new Mock<ILanguageService>();
        languageService.Setup(l => l.GetPairs()).Returns(new List<LanguagePair>
        {
            new("auto", "RU")
        });

        var alertService = new Mock<IUiAlertService>();
        var uiLocalization = new Mock<IUiLocalizationService>();
        var vm = new MainViewModel(translator.Object, languageService.Object, alertService.Object, uiLocalization.Object);

        vm.SelectedLangTo = vm.LanguagesTo.Find(l => l.Code == "RU");
        vm.OriginalText = "Hello";

        await Task.Delay(500);

        alertService.Verify(a => a.ShowError(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.Is<string?>(d => d != null && d.Contains("DeepL Error")),
            It.IsAny<System.Exception?>()), Times.Once);
    }

    [Test]
    public async Task TranslationError_DoesNotShowAlert_WhenTriggeredByCommand()
    {
        var translator = new Mock<ITranslator>();
        translator.SetupSequence(t => t.TranslateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync(new TranslationResult("OK", null))
            .ReturnsAsync(new TranslationResult("[DeepL Error: test]", null));

        var languageService = new Mock<ILanguageService>();
        languageService.Setup(l => l.GetPairs()).Returns(new List<LanguagePair>
        {
            new("auto", "RU")
        });

        var alertService = new Mock<IUiAlertService>();
        var uiLocalization = new Mock<IUiLocalizationService>();
        var vm = new MainViewModel(translator.Object, languageService.Object, alertService.Object, uiLocalization.Object);

        vm.SelectedLangTo = vm.LanguagesTo.Find(l => l.Code == "RU");
        vm.OriginalText = "Hello";
        vm.TriggerTranslation();

        await Task.Delay(500);

        alertService.Verify(a => a.ShowError(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<System.Exception?>()), Times.Never);
    }

    [Test]
    public void LanguageService_ShowsAlert_OnLoadFailure()
    {
        var configuration = new ThrowingConfiguration();
        var settingsStore = new Mock<IAppSettingsStore>();
        settingsStore.Setup(s => s.UpdateSectionAsync(It.IsAny<string>(), It.IsAny<It.IsAnyType>(), It.IsAny<System.Threading.CancellationToken>()))
            .Returns(Task.CompletedTask);

        var alertService = new Mock<IUiAlertService>();

        _ = new JsonLanguageService(configuration, settingsStore.Object, alertService.Object);

        alertService.Verify(a => a.ShowError(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<System.Exception?>()), Times.Once);
    }

    [Test]
    public void LanguageService_ShowsAlert_OnSaveFailure()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Languages:Pairs:0:Source"] = "auto",
                ["Languages:Pairs:0:Target"] = "RU"
            })
            .Build();

        var settingsStore = new Mock<IAppSettingsStore>();
        settingsStore.Setup(s => s.UpdateSectionAsync(It.IsAny<string>(), It.IsAny<It.IsAnyType>(), It.IsAny<System.Threading.CancellationToken>()))
            .Throws(new System.InvalidOperationException("Write failed"));

        var alertService = new Mock<IUiAlertService>();

        var service = new JsonLanguageService(config, settingsStore.Object, alertService.Object);
        service.AddPair(new LanguagePair("EN-US", "RU"));

        alertService.Verify(a => a.ShowError(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string?>(),
            It.IsAny<System.Exception?>()), Times.Once);
    }

    private sealed class ThrowingConfiguration : IConfiguration
    {
        public string? this[string key]
        {
            get => throw new System.InvalidOperationException("Config read failed");
            set => throw new System.InvalidOperationException("Config read failed");
        }

        public IEnumerable<IConfigurationSection> GetChildren()
            => throw new System.InvalidOperationException("Config read failed");

        public IChangeToken GetReloadToken()
            => throw new System.InvalidOperationException("Config read failed");

        public IConfigurationSection GetSection(string key)
            => throw new System.InvalidOperationException("Config read failed");
    }
}

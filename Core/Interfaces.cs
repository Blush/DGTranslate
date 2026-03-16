using Core.Input;

namespace Core;

// Contracts
public interface IHotkeyProvider
{
    IEnumerable<HotkeyRegistration> GetHotkeys();
}
public interface IClipboardService
{
    Task<(bool ok, string? text)> ReadTextAsync();
    Task<object?> CaptureSnapshotAsync();
    Task<bool> WriteTextAsync(string text);
    Task<string?> WriteTemporaryTextAsync(string text);
    Task RestoreAsync(object? snapshot);
    Task RestoreSnapshotIfOwnedAsync(object? snapshot, string ownershipToken);
    bool IsHtmlFormatAvailable();
    Task<string?> GetHtmlTextAsync();
}
public interface IInputService 
{ 
    void SendCtrlC(); 
    void SendCtrlV();
    void SendBackspace();
    void SendBackspace(int count);
    void SendSelectWord(); // Ctrl+Shift+Left
    void SendSelectToHome(); // Shift+Home
    void SendRight();
    void SendReleaseModifiers(); // Release Ctrl, Shift, Alt, Win
    void SendText(string text);
}
public interface IFocusService 
{ 
    nint GetForegroundWindow(); 
    void ReturnFocus(nint hwnd); 
    string GetActiveLayout(); // Returns HKL as a string
    void SwitchLanguage(string hklString);
}
public interface ILanguageService
{
    IReadOnlyList<LanguagePair> GetPairs();
    LanguagePair GetCurrentPair();
    void SetCurrentPair(LanguagePair pair);
    void AddPair(LanguagePair pair);
    void RemovePair(LanguagePair pair);
}
public record TranslationResult(string Text, string? DetectedSourceLanguage);
public interface ITranslator { Task<TranslationResult> TranslateAsync(string text, string fromLang, string toLang, CancellationToken ct); }
public interface IExamplesSink { Task AddAsync(string original, string translated, string? note, CancellationToken ct); }

public interface IAutostartService
{
    bool IsAutostartEnabled();
    void SetAutostart(bool enabled);
}

public interface ILayoutProvider
{
    IReadOnlyDictionary<char, char> GetLayoutMap(string hkl);
}



using Core.Input;

namespace Core;

// Контракты
public interface IHotkeyService
{
    void Register(Hotkey key, Action callback); 
    void UnregisterAll();
}
public interface IClipboardService
{
    Task<(bool ok, string? text, object? snapshot)> ReadTextAsync();
    Task<bool> WriteTextAsync(string text);
    Task RestoreAsync(object? snapshot);
}
public interface IInputService { void SendCtrlC(); }
public interface IFocusService { nint GetForegroundWindow(); void ReturnFocus(nint hwnd); }
public interface ITranslator { Task<string> TranslateAsync(string text, string toLang, CancellationToken ct); }
public interface IExamplesSink { Task AddAsync(string original, string translated, string? note, CancellationToken ct); }



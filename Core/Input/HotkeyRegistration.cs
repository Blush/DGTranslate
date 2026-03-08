namespace Core.Input;

public readonly record struct HotkeyRegistration(HotkeyTrigger Trigger, Action Callback);

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Core;
using DGTranslate.Resources;
using DGTranslate.Services;

namespace DGTranslate.ViewModels;

public sealed class SettingsViewModel : INotifyPropertyChanged
{
    private readonly KeyboardOptions _original;
    private readonly IAppSettingsStore _settingsStore;

    private bool _allowQuickTranslate;
    private bool _allowSwitchLanguage;
    private SwitchLanguageScheme _switchLanguageScheme;
    private string _leftKeyLanguage = "";
    private string _rightKeyLanguage = "";
    private int _doubleCtrlDelayMs;

    private KeyboardLayoutItem? _selectedLeftLayout;
    private KeyboardLayoutItem? _selectedRightLayout;
    private EnumOption<SwitchLanguageScheme>? _selectedScheme;

    public event PropertyChangedEventHandler? PropertyChanged;

    public SettingsViewModel(
        KeyboardOptions options,
        IKeyboardLayoutService layoutService,
        IAppSettingsStore settingsStore)
    {
        _original = CloneOptions(options);
        _settingsStore = settingsStore;

        Layouts = layoutService.GetInstalledLayouts();
        Schemes = BuildSchemes();

        _allowQuickTranslate = options.AllowQuickTranslate;
        _allowSwitchLanguage = options.AllowSwitchLanguage;
        _switchLanguageScheme = options.SwitchLanguageScheme;
        _leftKeyLanguage = options.LeftKeyLanguage;
        _rightKeyLanguage = options.RightKeyLanguage;
        _doubleCtrlDelayMs = options.DoubleCtrlDelayMs;

        SelectedLeftLayout = Layouts.FirstOrDefault(l => string.Equals(l.Code, _leftKeyLanguage, StringComparison.OrdinalIgnoreCase));
        SelectedRightLayout = Layouts.FirstOrDefault(l => string.Equals(l.Code, _rightKeyLanguage, StringComparison.OrdinalIgnoreCase));
        SelectedScheme = Schemes.FirstOrDefault(s => s.Value == _switchLanguageScheme);
    }

    public IReadOnlyList<KeyboardLayoutItem> Layouts { get; }
    public IReadOnlyList<EnumOption<SwitchLanguageScheme>> Schemes { get; }

    public bool AllowQuickTranslate
    {
        get => _allowQuickTranslate;
        set => SetField(ref _allowQuickTranslate, value);
    }

    public bool AllowSwitchLanguage
    {
        get => _allowSwitchLanguage;
        set => SetField(ref _allowSwitchLanguage, value);
    }

    public EnumOption<SwitchLanguageScheme>? SelectedScheme
    {
        get => _selectedScheme;
        set
        {
            if (SetField(ref _selectedScheme, value))
                _switchLanguageScheme = value?.Value ?? _switchLanguageScheme;
        }
    }

    public KeyboardLayoutItem? SelectedLeftLayout
    {
        get => _selectedLeftLayout;
        set
        {
            if (SetField(ref _selectedLeftLayout, value))
                _leftKeyLanguage = value?.Code ?? _leftKeyLanguage;
        }
    }

    public KeyboardLayoutItem? SelectedRightLayout
    {
        get => _selectedRightLayout;
        set
        {
            if (SetField(ref _selectedRightLayout, value))
                _rightKeyLanguage = value?.Code ?? _rightKeyLanguage;
        }
    }

    public int DoubleCtrlDelayMs
    {
        get => _doubleCtrlDelayMs;
        set => SetField(ref _doubleCtrlDelayMs, value);
    }

    public bool HasChanges => !OptionsEqual(_original, BuildOptionsSnapshot());

    public Task SaveAsync()
    {
        var updated = BuildOptionsSnapshot();
        return _settingsStore.UpdateKeyboardOptionsAsync(updated);
    }

    public void Reset()
    {
        AllowQuickTranslate = _original.AllowQuickTranslate;
        AllowSwitchLanguage = _original.AllowSwitchLanguage;
        DoubleCtrlDelayMs = _original.DoubleCtrlDelayMs;

        SelectedScheme = Schemes.FirstOrDefault(s => s.Value == _original.SwitchLanguageScheme);
        SelectedLeftLayout = Layouts.FirstOrDefault(l => string.Equals(l.Code, _original.LeftKeyLanguage, StringComparison.OrdinalIgnoreCase));
        SelectedRightLayout = Layouts.FirstOrDefault(l => string.Equals(l.Code, _original.RightKeyLanguage, StringComparison.OrdinalIgnoreCase));
    }

    private KeyboardOptions BuildOptionsSnapshot()
        => new()
        {
            AllowQuickTranslate = AllowQuickTranslate,
            AllowSwitchLanguage = AllowSwitchLanguage,
            SwitchLanguageScheme = _switchLanguageScheme,
            LeftKeyLanguage = _leftKeyLanguage,
            RightKeyLanguage = _rightKeyLanguage,
            DoubleCtrlDelayMs = DoubleCtrlDelayMs
        };

    private static KeyboardOptions CloneOptions(KeyboardOptions source)
        => new()
        {
            AllowQuickTranslate = source.AllowQuickTranslate,
            AllowSwitchLanguage = source.AllowSwitchLanguage,
            SwitchLanguageScheme = source.SwitchLanguageScheme,
            LeftKeyLanguage = source.LeftKeyLanguage,
            RightKeyLanguage = source.RightKeyLanguage,
            DoubleCtrlDelayMs = source.DoubleCtrlDelayMs
        };

    private static bool OptionsEqual(KeyboardOptions a, KeyboardOptions b)
        => a.AllowQuickTranslate == b.AllowQuickTranslate
           && a.AllowSwitchLanguage == b.AllowSwitchLanguage
           && a.SwitchLanguageScheme == b.SwitchLanguageScheme
           && string.Equals(a.LeftKeyLanguage, b.LeftKeyLanguage, StringComparison.OrdinalIgnoreCase)
           && string.Equals(a.RightKeyLanguage, b.RightKeyLanguage, StringComparison.OrdinalIgnoreCase)
           && a.DoubleCtrlDelayMs == b.DoubleCtrlDelayMs;

    private static IReadOnlyList<EnumOption<SwitchLanguageScheme>> BuildSchemes()
        => new List<EnumOption<SwitchLanguageScheme>>
        {
            new(SwitchLanguageScheme.DualControl, AppResources.GetString("Settings_Scheme_DualCtrl", "Dual Ctrl")),
            new(SwitchLanguageScheme.DualControlShift, AppResources.GetString("Settings_Scheme_DualCtrlShift", "Dual Ctrl + Shift"))
        };

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}

public sealed record EnumOption<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

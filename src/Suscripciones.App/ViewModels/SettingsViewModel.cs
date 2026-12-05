using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using Suscripciones.App.Services;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;

namespace Suscripciones.App.ViewModels;

public sealed class ThemeOptionItem : ObservableObject
{
    private bool _isSelected;

    public ThemeOptionItem(string id, string nameKey, string accentHex, bool isCustom = false, string? customName = null)
    {
        Id = id;
        NameKey = nameKey;
        IsCustom = isCustom;
        CustomName = customName;
        AccentBrush = BrushFrom(accentHex);
    }

    public string Id { get; }
    public string NameKey { get; }
    public bool IsCustom { get; }
    public string? CustomName { get; }
    public Brush AccentBrush { get; }

    public string DisplayName => IsCustom
        ? (string.IsNullOrWhiteSpace(CustomName) ? Loc.T("Theme_CustomUntitled") : CustomName!)
        : Loc.T(NameKey);

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }

    public void RefreshName() => Raise(nameof(DisplayName));

    private static Brush BrushFrom(string hex)
    {
        if (!ColorHex.TryParse(hex, out var a, out var r, out var g, out var b))
            return new SolidColorBrush(Color.FromRgb(0x00, 0x78, 0xD4));
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

public sealed class SettingsViewModel : ObservableObject
{
    private static readonly string[] CurrencyList = { "USD", "EUR", "MXN", "COP", "PEN", "ARS", "CLP", "BRL", "GBP" };

    private readonly AppSettings _settings;
    private readonly Action _onSaved;
    private readonly Action? _onThemePreview;

    private int _defaultAlertDays;
    private int _cardAlertDays;
    private string _timeText;
    private string _currency;
    private bool _startWithWindows;
    private bool _closeToTray;
    private bool _startMinimized;
    private string _newBrand = "";
    private string? _selectedBrand;
    private string _status = "";
    private bool _statusIsError;
    private string _selectedThemeId;
    private ThemeOptionItem? _selectedThemeOption;
    private string _customName = "";
    private string _customAccentHex = "#0078D4";
    private bool _customIsDark = true;

    public SettingsViewModel(AppSettings settings, Action onSaved, Action? onThemePreview = null)
    {
        _settings = settings;
        _onSaved = onSaved;
        _onThemePreview = onThemePreview;

        _defaultAlertDays = settings.DefaultAlertDays;
        _cardAlertDays = settings.CardAlertDays;
        _timeText = settings.DefaultAlertTime.ToString("HH:mm", CultureInfo.InvariantCulture);
        _currency = settings.DefaultCurrency;
        _startWithWindows = settings.StartWithWindows;
        _closeToTray = settings.CloseToTray;
        _startMinimized = settings.StartMinimized;
        _selectedThemeId = string.IsNullOrWhiteSpace(settings.ThemeId) ? ThemeIds.System : settings.ThemeId;
        Brands = new ObservableCollection<string>(settings.CardBrands);
        ThemeOptions = new ObservableCollection<ThemeOptionItem>();
        RebuildThemeOptions();

        AddBrandCommand = new RelayCommand(AddBrand, () => !string.IsNullOrWhiteSpace(NewBrand));
        RemoveBrandCommand = new RelayCommand(RemoveBrand, () => SelectedBrand is not null && Brands.Count > 1);
        RestoreBrandsCommand = new RelayCommand(() =>
        {
            Brands.Clear();
            foreach (var b in AppSettings.DefaultCardBrands) Brands.Add(b);
        });
        SelectThemeCommand = new RelayCommand(p => SelectTheme(p as ThemeOptionItem));
        AddCustomThemeCommand = new RelayCommand(AddCustomTheme);
        DeleteCustomThemeCommand = new RelayCommand(DeleteCustomTheme, () => IsEditingCustom);
        PickAccentCommand = new RelayCommand(PickAccent);
        SaveCommand = new RelayCommand(Save);
    }

    public string[] Currencies => CurrencyList;
    public ObservableCollection<ThemeOptionItem> ThemeOptions { get; }

    public int DefaultAlertDays
    {
        get => _defaultAlertDays;
        set { if (Set(ref _defaultAlertDays, Math.Clamp(value, 0, 365))) Raise(nameof(DefaultAlertDaysText)); }
    }
    public int CardAlertDays
    {
        get => _cardAlertDays;
        set { if (Set(ref _cardAlertDays, Math.Clamp(value, 0, 365))) Raise(nameof(CardAlertDaysText)); }
    }
    public string DefaultAlertDaysText => Loc.T("Settings_DaysBeforeFmt", DefaultAlertDays);
    public string CardAlertDaysText => Loc.T("Settings_DaysBeforeFmt", CardAlertDays);

    public string SelectedThemeId
    {
        get => _selectedThemeId;
        private set => Set(ref _selectedThemeId, value);
    }

    public ThemeOptionItem? SelectedThemeOption
    {
        get => _selectedThemeOption;
        private set
        {
            if (Set(ref _selectedThemeOption, value))
            {
                Raise(nameof(IsEditingCustom));
                Raise(nameof(ShowCustomEditor));
            }
        }
    }

    public bool IsEditingCustom => SelectedThemeOption?.IsCustom == true;
    public bool ShowCustomEditor => IsEditingCustom;

    public string CustomName
    {
        get => _customName;
        set
        {
            if (!Set(ref _customName, value)) return;
            SyncCustomToSettings();
            RebuildThemeOptions(keepSelection: true);
            PreviewTheme();
        }
    }

    public string CustomAccentHex
    {
        get => _customAccentHex;
        set
        {
            var normalized = ColorHex.Normalize(value, _customAccentHex);
            if (!Set(ref _customAccentHex, normalized)) return;
            Raise(nameof(CustomAccentBrush));
            SyncCustomToSettings();
            RebuildThemeOptions(keepSelection: true);
            PreviewTheme();
        }
    }

    public Brush CustomAccentBrush
    {
        get
        {
            if (!ColorHex.TryParse(CustomAccentHex, out var a, out var r, out var g, out var b))
                return Brushes.DodgerBlue;
            return new SolidColorBrush(Color.FromArgb(a, r, g, b));
        }
    }

    public bool CustomIsDark
    {
        get => _customIsDark;
        set
        {
            if (!Set(ref _customIsDark, value)) return;
            Raise(nameof(CustomIsDarkRadio));
            Raise(nameof(CustomIsLightRadio));
            SyncCustomToSettings();
            PreviewTheme();
        }
    }

    /// <summary>Radio oscuro: solo reacciona a true (GroupName desmarca el otro).</summary>
    public bool CustomIsDarkRadio
    {
        get => CustomIsDark;
        set { if (value) CustomIsDark = true; }
    }

    /// <summary>Radio claro: solo reacciona a true (GroupName desmarca el otro).</summary>
    public bool CustomIsLightRadio
    {
        get => !CustomIsDark;
        set { if (value) CustomIsDark = false; }
    }

    /// <summary>Vuelve a calcular los textos dependientes del idioma.</summary>
    public void RefreshTexts()
    {
        Raise(nameof(DefaultAlertDaysText));
        Raise(nameof(CardAlertDaysText));
        foreach (var t in ThemeOptions) t.RefreshName();
        Status = "";
    }

    /// <summary>Recarga los controles desde <see cref="AppSettings"/> (p. ej. tras importar un respaldo).</summary>
    public void Reload()
    {
        DefaultAlertDays = _settings.DefaultAlertDays;
        CardAlertDays = _settings.CardAlertDays;
        TimeText = _settings.DefaultAlertTime.ToString("HH:mm", CultureInfo.InvariantCulture);
        Currency = _settings.DefaultCurrency;
        StartWithWindows = _settings.StartWithWindows;
        CloseToTray = _settings.CloseToTray;
        StartMinimized = _settings.StartMinimized;
        SelectedThemeId = string.IsNullOrWhiteSpace(_settings.ThemeId) ? ThemeIds.System : _settings.ThemeId;
        Brands.Clear();
        foreach (var b in _settings.CardBrands) Brands.Add(b);
        SelectedBrand = null;
        RebuildThemeOptions();
        StatusIsError = false;
        Status = "";
        RefreshTexts();
        PreviewTheme();
    }

    public string TimeText { get => _timeText; set => Set(ref _timeText, value); }
    public string Currency { get => _currency; set => Set(ref _currency, value); }
    public bool StartWithWindows { get => _startWithWindows; set => Set(ref _startWithWindows, value); }
    public bool CloseToTray { get => _closeToTray; set => Set(ref _closeToTray, value); }
    public bool StartMinimized { get => _startMinimized; set => Set(ref _startMinimized, value); }

    public ObservableCollection<string> Brands { get; }
    public string NewBrand { get => _newBrand; set => Set(ref _newBrand, value); }
    public string? SelectedBrand { get => _selectedBrand; set => Set(ref _selectedBrand, value); }

    public string Status { get => _status; private set => Set(ref _status, value); }
    public bool StatusIsError { get => _statusIsError; private set => Set(ref _statusIsError, value); }

    public ICommand AddBrandCommand { get; }
    public ICommand RemoveBrandCommand { get; }
    public ICommand RestoreBrandsCommand { get; }
    public ICommand SelectThemeCommand { get; }
    public ICommand AddCustomThemeCommand { get; }
    public ICommand DeleteCustomThemeCommand { get; }
    public ICommand PickAccentCommand { get; }
    public ICommand SaveCommand { get; }

    private void RebuildThemeOptions(bool keepSelection = false)
    {
        var selected = keepSelection ? SelectedThemeId : _selectedThemeId;
        ThemeOptions.Clear();

        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.System, "Theme_System", "#808080"));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.Light, "Theme_Light", "#F3F3F3"));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.Dark, "Theme_Dark", "#202020"));

        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.MidnightBlue, "Theme_MidnightBlue",
            ThemeService.FindPreset(ThemeIds.MidnightBlue)!.AccentHex));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.Emerald, "Theme_Emerald",
            ThemeService.FindPreset(ThemeIds.Emerald)!.AccentHex));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.ElectricBlue, "Theme_ElectricBlue",
            ThemeService.FindPreset(ThemeIds.ElectricBlue)!.AccentHex));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.ElectricOrange, "Theme_ElectricOrange",
            ThemeService.FindPreset(ThemeIds.ElectricOrange)!.AccentHex));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.Amethyst, "Theme_Amethyst",
            ThemeService.FindPreset(ThemeIds.Amethyst)!.AccentHex));

        foreach (var c in _settings.CustomThemes)
        {
            ThemeOptions.Add(new ThemeOptionItem(c.Id, "Theme_Custom", c.AccentHex, isCustom: true, customName: c.Name));
        }

        var match = ThemeOptions.FirstOrDefault(t => t.Id.Equals(selected, StringComparison.OrdinalIgnoreCase))
                    ?? ThemeOptions[0];
        foreach (var t in ThemeOptions) t.IsSelected = t == match;
        SelectedThemeId = match.Id;
        SelectedThemeOption = match;
        LoadCustomEditor(match);
    }

    private void SelectTheme(ThemeOptionItem? item)
    {
        if (item is null) return;
        foreach (var t in ThemeOptions) t.IsSelected = t == item;
        SelectedThemeId = item.Id;
        SelectedThemeOption = item;
        LoadCustomEditor(item);
        PreviewTheme();
    }

    private void LoadCustomEditor(ThemeOptionItem item)
    {
        if (!item.IsCustom)
        {
            Raise(nameof(ShowCustomEditor));
            Raise(nameof(IsEditingCustom));
            return;
        }

        var theme = _settings.CustomThemes.FirstOrDefault(t => t.Id == item.Id);
        if (theme is null) return;
        _customName = theme.Name;
        _customAccentHex = ColorHex.Normalize(theme.AccentHex);
        _customIsDark = theme.IsDark;
        Raise(nameof(CustomName));
        Raise(nameof(CustomAccentHex));
        Raise(nameof(CustomAccentBrush));
        Raise(nameof(CustomIsDark));
        Raise(nameof(CustomIsDarkRadio));
        Raise(nameof(CustomIsLightRadio));
        Raise(nameof(ShowCustomEditor));
        Raise(nameof(IsEditingCustom));
    }

    private void SyncCustomToSettings()
    {
        if (SelectedThemeOption is not { IsCustom: true }) return;
        var theme = _settings.CustomThemes.FirstOrDefault(t => t.Id == SelectedThemeOption.Id);
        if (theme is null) return;
        theme.Name = CustomName.Trim();
        theme.AccentHex = ColorHex.Normalize(CustomAccentHex);
        theme.IsDark = CustomIsDark;
    }

    private void AddCustomTheme()
    {
        var theme = new ColorTheme
        {
            Name = Loc.T("Theme_CustomDefaultName", _settings.CustomThemes.Count + 1),
            AccentHex = "#0078D4",
            IsDark = true
        };
        _settings.CustomThemes.Add(theme);
        SelectedThemeId = theme.Id;
        RebuildThemeOptions();
        PreviewTheme();
    }

    private void DeleteCustomTheme()
    {
        if (SelectedThemeOption is not { IsCustom: true }) return;
        _settings.CustomThemes.RemoveAll(t => t.Id == SelectedThemeOption.Id);
        SelectedThemeId = ThemeIds.System;
        RebuildThemeOptions();
        PreviewTheme();
    }

    private void PickAccent()
    {
        using var dlg = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            AnyColor = true
        };
        if (ColorHex.TryParse(CustomAccentHex, out _, out var r, out var g, out var b))
            dlg.Color = System.Drawing.Color.FromArgb(r, g, b);

        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        CustomAccentHex = ColorHex.ToHex(dlg.Color.R, dlg.Color.G, dlg.Color.B);
    }

    private void PreviewTheme()
    {
        _settings.ThemeId = SelectedThemeId;
        SyncCustomToSettings();
        _onThemePreview?.Invoke();
    }

    private void AddBrand()
    {
        var name = NewBrand.Trim();
        if (name.Length == 0) return;
        if (!Brands.Contains(name, StringComparer.OrdinalIgnoreCase)) Brands.Add(name);
        NewBrand = "";
    }

    private void RemoveBrand()
    {
        if (SelectedBrand is null || Brands.Count <= 1) return;
        Brands.Remove(SelectedBrand);
    }

    private void Save()
    {
        if (!TimeOnly.TryParseExact(TimeText.Trim(), new[] { "H:mm", "HH:mm" }, CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var time))
        {
            StatusIsError = true;
            Status = Loc.T("Settings_TimeError");
            return;
        }

        SyncCustomToSettings();

        _settings.DefaultAlertDays = DefaultAlertDays;
        _settings.CardAlertDays = CardAlertDays;
        _settings.DefaultAlertTime = time;
        _settings.DefaultCurrency = string.IsNullOrWhiteSpace(Currency) ? "USD" : Currency.Trim().ToUpperInvariant();
        _settings.StartWithWindows = StartWithWindows;
        _settings.CloseToTray = CloseToTray;
        _settings.StartMinimized = StartMinimized;
        _settings.CardBrands = Brands.ToList();
        _settings.ThemeId = SelectedThemeId;

        _onSaved();
        StatusIsError = false;
        Status = Loc.T("Settings_Saved");
    }
}

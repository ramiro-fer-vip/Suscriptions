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

    public ThemeOptionItem(string id, string nameKey, string swatchHex, bool isCustom = false, string? customName = null)
    {
        Id = id;
        NameKey = nameKey;
        IsCustom = isCustom;
        CustomName = customName;
        AccentBrush = BrushFrom(swatchHex);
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
    private int _certificateAlertDays;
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
    private string _customWindowHex = "#202020";
    private string _customLayerHex = "#2A2A2A";
    private string _customCardHex = "#333333";
    private string _customTextHex = "#F8FAFC";
    private string _customRenewalHex = "#0F766E";
    private string _customDaysBadgeHex = "#9A3412";
    private string _customDaysBadgeTextHex = "#FFFFFF";
    private string _customCriticalBadgeHex = "#9F1239";
    private string _customCriticalBadgeTextHex = "#FFFFFF";
    private bool _customIsDark = true;

    public SettingsViewModel(AppSettings settings, Action onSaved, Action? onThemePreview = null)
    {
        _settings = settings;
        _onSaved = onSaved;
        _onThemePreview = onThemePreview;

        _defaultAlertDays = settings.DefaultAlertDays;
        _cardAlertDays = settings.CardAlertDays;
        _certificateAlertDays = settings.CertificateAlertDays;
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
        CopyThemeCommand = new RelayCommand(CopySelectedTheme, () => SelectedThemeOption is not null);
        SaveCustomThemeCommand = new RelayCommand(SaveCustomTheme, () => IsEditingCustom);
        DeleteCustomThemeCommand = new RelayCommand(DeleteCustomTheme, () => IsEditingCustom);
        PickAccentCommand = new RelayCommand(() => PickColor(() => CustomAccentHex, v => CustomAccentHex = v));
        PickWindowCommand = new RelayCommand(() => PickColor(() => CustomWindowHex, v => CustomWindowHex = v));
        PickLayerCommand = new RelayCommand(() => PickColor(() => CustomLayerHex, v => CustomLayerHex = v));
        PickCardCommand = new RelayCommand(() => PickColor(() => CustomCardHex, v => CustomCardHex = v));
        PickTextCommand = new RelayCommand(() => PickColor(() => CustomTextHex, v => CustomTextHex = v));
        PickRenewalCommand = new RelayCommand(() => PickColor(() => CustomRenewalHex, v => CustomRenewalHex = v));
        PickDaysBadgeCommand = new RelayCommand(() => PickColor(() => CustomDaysBadgeHex, v => CustomDaysBadgeHex = v));
        PickDaysBadgeTextCommand = new RelayCommand(() => PickColor(() => CustomDaysBadgeTextHex, v => CustomDaysBadgeTextHex = v));
        PickCriticalBadgeCommand = new RelayCommand(() => PickColor(() => CustomCriticalBadgeHex, v => CustomCriticalBadgeHex = v));
        PickCriticalBadgeTextCommand = new RelayCommand(() => PickColor(() => CustomCriticalBadgeTextHex, v => CustomCriticalBadgeTextHex = v));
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
    public int CertificateAlertDays
    {
        get => _certificateAlertDays;
        set { if (Set(ref _certificateAlertDays, Math.Clamp(value, 0, 365))) Raise(nameof(CertificateAlertDaysText)); }
    }
    public string CertificateAlertDaysText => Loc.T("Settings_DaysBeforeFmt", CertificateAlertDays);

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
        set => SetCustomHex(ref _customAccentHex, value, nameof(CustomAccentHex), nameof(CustomAccentBrush), rebuildSwatch: true);
    }
    public Brush CustomAccentBrush => BrushOf(CustomAccentHex);

    public string CustomWindowHex
    {
        get => _customWindowHex;
        set => SetCustomHex(ref _customWindowHex, value, nameof(CustomWindowHex), nameof(CustomWindowBrush));
    }
    public Brush CustomWindowBrush => BrushOf(CustomWindowHex);

    public string CustomLayerHex
    {
        get => _customLayerHex;
        set => SetCustomHex(ref _customLayerHex, value, nameof(CustomLayerHex), nameof(CustomLayerBrush));
    }
    public Brush CustomLayerBrush => BrushOf(CustomLayerHex);

    public string CustomCardHex
    {
        get => _customCardHex;
        set => SetCustomHex(ref _customCardHex, value, nameof(CustomCardHex), nameof(CustomCardBrush), rebuildSwatch: true);
    }
    public Brush CustomCardBrush => BrushOf(CustomCardHex);

    public string CustomTextHex
    {
        get => _customTextHex;
        set => SetCustomHex(ref _customTextHex, value, nameof(CustomTextHex), nameof(CustomTextBrush));
    }
    public Brush CustomTextBrush => BrushOf(CustomTextHex);

    public string CustomRenewalHex
    {
        get => _customRenewalHex;
        set => SetCustomHex(ref _customRenewalHex, value, nameof(CustomRenewalHex), nameof(CustomRenewalBrush));
    }
    public Brush CustomRenewalBrush => BrushOf(CustomRenewalHex);

    public string CustomDaysBadgeHex
    {
        get => _customDaysBadgeHex;
        set => SetCustomHex(ref _customDaysBadgeHex, value, nameof(CustomDaysBadgeHex), nameof(CustomDaysBadgeBrush));
    }
    public Brush CustomDaysBadgeBrush => BrushOf(CustomDaysBadgeHex);

    public string CustomDaysBadgeTextHex
    {
        get => _customDaysBadgeTextHex;
        set => SetCustomHex(ref _customDaysBadgeTextHex, value, nameof(CustomDaysBadgeTextHex), nameof(CustomDaysBadgeTextBrush));
    }
    public Brush CustomDaysBadgeTextBrush => BrushOf(CustomDaysBadgeTextHex);

    public string CustomCriticalBadgeHex
    {
        get => _customCriticalBadgeHex;
        set => SetCustomHex(ref _customCriticalBadgeHex, value, nameof(CustomCriticalBadgeHex), nameof(CustomCriticalBadgeBrush));
    }
    public Brush CustomCriticalBadgeBrush => BrushOf(CustomCriticalBadgeHex);

    public string CustomCriticalBadgeTextHex
    {
        get => _customCriticalBadgeTextHex;
        set => SetCustomHex(ref _customCriticalBadgeTextHex, value, nameof(CustomCriticalBadgeTextHex), nameof(CustomCriticalBadgeTextBrush));
    }
    public Brush CustomCriticalBadgeTextBrush => BrushOf(CustomCriticalBadgeTextHex);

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

    public bool CustomIsDarkRadio
    {
        get => CustomIsDark;
        set { if (value) CustomIsDark = true; }
    }

    public bool CustomIsLightRadio
    {
        get => !CustomIsDark;
        set { if (value) CustomIsDark = false; }
    }

    public void RefreshTexts()
    {
        Raise(nameof(DefaultAlertDaysText));
        Raise(nameof(CardAlertDaysText));
        Raise(nameof(CertificateAlertDaysText));
        foreach (var t in ThemeOptions) t.RefreshName();
        Status = "";
    }

    public void Reload()
    {
        DefaultAlertDays = _settings.DefaultAlertDays;
        CardAlertDays = _settings.CardAlertDays;
        CertificateAlertDays = _settings.CertificateAlertDays;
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
    public ICommand CopyThemeCommand { get; }
    public ICommand SaveCustomThemeCommand { get; }
    public ICommand DeleteCustomThemeCommand { get; }
    public ICommand PickAccentCommand { get; }
    public ICommand PickWindowCommand { get; }
    public ICommand PickLayerCommand { get; }
    public ICommand PickCardCommand { get; }
    public ICommand PickTextCommand { get; }
    public ICommand PickRenewalCommand { get; }
    public ICommand PickDaysBadgeCommand { get; }
    public ICommand PickDaysBadgeTextCommand { get; }
    public ICommand PickCriticalBadgeCommand { get; }
    public ICommand PickCriticalBadgeTextCommand { get; }
    public ICommand SaveCommand { get; }

    private void SetCustomHex(ref string field, string value, string hexProp, string brushProp, bool rebuildSwatch = false)
    {
        var normalized = ColorHex.Normalize(value, field);
        if (!Set(ref field, normalized, hexProp)) return;
        Raise(brushProp);
        SyncCustomToSettings();
        if (rebuildSwatch) RebuildThemeOptions(keepSelection: true);
        PreviewTheme();
    }

    private static Brush BrushOf(string hex)
    {
        if (!ColorHex.TryParse(hex, out var a, out var r, out var g, out var b))
            return Brushes.Gray;
        return new SolidColorBrush(Color.FromArgb(a, r, g, b));
    }

    private static string SwatchOf(ColorTheme? preset) =>
        !string.IsNullOrWhiteSpace(preset?.CardBackgroundHex)
            ? preset!.CardBackgroundHex!
            : preset?.AccentHex ?? "#808080";

    private void RebuildThemeOptions(bool keepSelection = false)
    {
        var selected = keepSelection ? SelectedThemeId : _selectedThemeId;
        ThemeOptions.Clear();

        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.System, "Theme_System", "#808080"));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.Light, "Theme_Light", "#F3F3F3"));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.Dark, "Theme_Dark", "#202020"));

        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.MidnightBlue, "Theme_MidnightBlue",
            SwatchOf(ThemeService.FindPreset(ThemeIds.MidnightBlue))));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.Emerald, "Theme_Emerald",
            SwatchOf(ThemeService.FindPreset(ThemeIds.Emerald))));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.ElectricBlue, "Theme_ElectricBlue",
            SwatchOf(ThemeService.FindPreset(ThemeIds.ElectricBlue))));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.ElectricOrange, "Theme_ElectricOrange",
            SwatchOf(ThemeService.FindPreset(ThemeIds.ElectricOrange))));
        ThemeOptions.Add(new ThemeOptionItem(ThemeIds.Amethyst, "Theme_Amethyst",
            SwatchOf(ThemeService.FindPreset(ThemeIds.Amethyst))));

        foreach (var c in _settings.CustomThemes)
        {
            var swatch = string.IsNullOrWhiteSpace(c.CardBackgroundHex) ? c.AccentHex : c.CardBackgroundHex!;
            ThemeOptions.Add(new ThemeOptionItem(c.Id, "Theme_Custom", swatch, isCustom: true, customName: c.Name));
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
        _customWindowHex = ColorHex.Normalize(theme.WindowBackgroundHex, theme.IsDark ? "#202020" : "#F3F3F3");
        _customLayerHex = ColorHex.Normalize(theme.LayerBackgroundHex, theme.IsDark ? "#2A2A2A" : "#F7F7F7");
        _customCardHex = ColorHex.Normalize(theme.CardBackgroundHex, theme.IsDark ? "#333333" : "#FFFFFF");
        _customTextHex = ColorHex.Normalize(theme.TextPrimaryHex, theme.IsDark ? "#F8FAFC" : "#0F172A");
        _customRenewalHex = ColorHex.Normalize(theme.RenewalChipHex, theme.IsDark ? "#059669" : "#0F766E");
        _customDaysBadgeHex = ColorHex.Normalize(theme.DaysBadgeHex, "#9A3412");
        _customDaysBadgeTextHex = ColorHex.Normalize(theme.DaysBadgeTextHex, "#FFFFFF");
        _customCriticalBadgeHex = ColorHex.Normalize(theme.CriticalBadgeHex, "#9F1239");
        _customCriticalBadgeTextHex = ColorHex.Normalize(theme.CriticalBadgeTextHex, "#FFFFFF");
        Raise(nameof(CustomName));
        Raise(nameof(CustomAccentHex));
        Raise(nameof(CustomAccentBrush));
        Raise(nameof(CustomWindowHex));
        Raise(nameof(CustomWindowBrush));
        Raise(nameof(CustomLayerHex));
        Raise(nameof(CustomLayerBrush));
        Raise(nameof(CustomCardHex));
        Raise(nameof(CustomCardBrush));
        Raise(nameof(CustomTextHex));
        Raise(nameof(CustomTextBrush));
        Raise(nameof(CustomRenewalHex));
        Raise(nameof(CustomRenewalBrush));
        Raise(nameof(CustomDaysBadgeHex));
        Raise(nameof(CustomDaysBadgeBrush));
        Raise(nameof(CustomDaysBadgeTextHex));
        Raise(nameof(CustomDaysBadgeTextBrush));
        Raise(nameof(CustomCriticalBadgeHex));
        Raise(nameof(CustomCriticalBadgeBrush));
        Raise(nameof(CustomCriticalBadgeTextHex));
        Raise(nameof(CustomCriticalBadgeTextBrush));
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
        theme.WindowBackgroundHex = ColorHex.Normalize(CustomWindowHex);
        theme.LayerBackgroundHex = ColorHex.Normalize(CustomLayerHex);
        theme.CardBackgroundHex = ColorHex.Normalize(CustomCardHex);
        theme.TextPrimaryHex = ColorHex.Normalize(CustomTextHex);
        theme.RenewalChipHex = ColorHex.Normalize(CustomRenewalHex);
        theme.DaysBadgeHex = ColorHex.Normalize(CustomDaysBadgeHex);
        theme.DaysBadgeTextHex = ColorHex.Normalize(CustomDaysBadgeTextHex);
        theme.CriticalBadgeHex = ColorHex.Normalize(CustomCriticalBadgeHex);
        theme.CriticalBadgeTextHex = ColorHex.Normalize(CustomCriticalBadgeTextHex);
    }

    private void AddCustomTheme()
    {
        var theme = new ColorTheme
        {
            Name = Loc.T("Theme_CustomDefaultName", _settings.CustomThemes.Count + 1),
            AccentHex = "#0078D4",
            IsDark = true,
            WindowBackgroundHex = "#1E1E1E",
            LayerBackgroundHex = "#252526",
            CardBackgroundHex = "#2D2D30",
            TextPrimaryHex = "#F3F3F3",
            RenewalChipHex = "#059669",
            DaysBadgeHex = "#9A3412",
            DaysBadgeTextHex = "#FFFFFF",
            CriticalBadgeHex = "#9F1239",
            CriticalBadgeTextHex = "#FFFFFF"
        };
        _settings.CustomThemes.Add(theme);
        SelectedThemeId = theme.Id;
        RebuildThemeOptions();
        PreviewTheme();
    }

    private void CopySelectedTheme()
    {
        var source = CaptureSelectedDefinition();
        if (source is null) return;

        var copy = new ColorTheme
        {
            Name = Loc.T("Theme_CopyName", SelectedThemeOption!.DisplayName),
            AccentHex = ColorHex.Normalize(source.AccentHex),
            IsDark = source.IsDark,
            WindowBackgroundHex = ColorHex.Normalize(source.WindowBackgroundHex, source.IsDark ? "#202020" : "#F3F3F3"),
            LayerBackgroundHex = ColorHex.Normalize(source.LayerBackgroundHex, source.IsDark ? "#2A2A2A" : "#F7F7F7"),
            CardBackgroundHex = ColorHex.Normalize(source.CardBackgroundHex, source.IsDark ? "#333333" : "#FFFFFF"),
            TextPrimaryHex = ColorHex.Normalize(source.TextPrimaryHex, source.IsDark ? "#F8FAFC" : "#0F172A"),
            RenewalChipHex = ColorHex.Normalize(source.RenewalChipHex, source.IsDark ? "#059669" : "#0F766E"),
            DaysBadgeHex = ColorHex.Normalize(source.DaysBadgeHex, "#9A3412"),
            DaysBadgeTextHex = ColorHex.Normalize(source.DaysBadgeTextHex, "#FFFFFF"),
            CriticalBadgeHex = ColorHex.Normalize(source.CriticalBadgeHex, "#9F1239"),
            CriticalBadgeTextHex = ColorHex.Normalize(source.CriticalBadgeTextHex, "#FFFFFF")
        };
        _settings.CustomThemes.Add(copy);
        SelectedThemeId = copy.Id;
        RebuildThemeOptions();
        PreviewTheme();
        StatusIsError = false;
        Status = Loc.T("Theme_Copied");
    }

    private ColorTheme? CaptureSelectedDefinition()
    {
        if (SelectedThemeOption is null) return null;
        if (SelectedThemeOption.IsCustom)
        {
            SyncCustomToSettings();
            return _settings.CustomThemes.FirstOrDefault(t => t.Id == SelectedThemeOption.Id);
        }

        var preset = ThemeService.FindPreset(SelectedThemeOption.Id);
        if (preset is not null) return preset;

        // Sistema / Claro / Oscuro: plantilla razonable para empezar a editar.
        return SelectedThemeOption.Id switch
        {
            ThemeIds.Light => new ColorTheme
            {
                Name = Loc.T("Theme_Light"),
                IsDark = false,
                AccentHex = "#0078D4",
                WindowBackgroundHex = "#F3F3F3",
                LayerBackgroundHex = "#F9F9F9",
                CardBackgroundHex = "#FFFFFF",
                TextPrimaryHex = "#0F172A",
                RenewalChipHex = "#0F766E",
                DaysBadgeHex = "#9A3412",
                DaysBadgeTextHex = "#FFFFFF",
                CriticalBadgeHex = "#9F1239",
                CriticalBadgeTextHex = "#FFFFFF"
            },
            ThemeIds.Dark => new ColorTheme
            {
                Name = Loc.T("Theme_Dark"),
                IsDark = true,
                AccentHex = "#60CDFF",
                WindowBackgroundHex = "#202020",
                LayerBackgroundHex = "#2C2C2C",
                CardBackgroundHex = "#2D2D30",
                TextPrimaryHex = "#F3F3F3",
                RenewalChipHex = "#059669",
                DaysBadgeHex = "#9A3412",
                DaysBadgeTextHex = "#FFFFFF",
                CriticalBadgeHex = "#9F1239",
                CriticalBadgeTextHex = "#FFFFFF"
            },
            _ => new ColorTheme
            {
                Name = Loc.T("Theme_System"),
                IsDark = true,
                AccentHex = "#0078D4",
                WindowBackgroundHex = "#202020",
                LayerBackgroundHex = "#2A2A2A",
                CardBackgroundHex = "#333333",
                TextPrimaryHex = "#F3F3F3",
                RenewalChipHex = "#059669",
                DaysBadgeHex = "#9A3412",
                DaysBadgeTextHex = "#FFFFFF",
                CriticalBadgeHex = "#9F1239",
                CriticalBadgeTextHex = "#FFFFFF"
            }
        };
    }

    private void SaveCustomTheme()
    {
        if (!IsEditingCustom) return;
        SyncCustomToSettings();
        PreviewTheme();
        StatusIsError = false;
        Status = Loc.T("Theme_CustomSaved");
    }

    private void DeleteCustomTheme()
    {
        if (SelectedThemeOption is not { IsCustom: true }) return;
        _settings.CustomThemes.RemoveAll(t => t.Id == SelectedThemeOption.Id);
        SelectedThemeId = ThemeIds.System;
        RebuildThemeOptions();
        PreviewTheme();
    }

    private void PickColor(Func<string> get, Action<string> set)
    {
        using var dlg = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            AnyColor = true
        };
        if (ColorHex.TryParse(get(), out byte _, out var r, out var g, out var b))
            dlg.Color = System.Drawing.Color.FromArgb(r, g, b);

        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        set(ColorHex.ToHex(dlg.Color.R, dlg.Color.G, dlg.Color.B));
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
        _settings.CertificateAlertDays = CertificateAlertDays;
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

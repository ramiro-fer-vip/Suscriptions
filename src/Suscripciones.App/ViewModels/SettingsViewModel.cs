using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;

namespace Suscripciones.App.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private static readonly string[] CurrencyList = { "USD", "EUR", "MXN", "COP", "PEN", "ARS", "CLP", "BRL", "GBP" };

    private readonly AppSettings _settings;
    private readonly Action _onSaved;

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

    public SettingsViewModel(AppSettings settings, Action onSaved)
    {
        _settings = settings;
        _onSaved = onSaved;

        _defaultAlertDays = settings.DefaultAlertDays;
        _cardAlertDays = settings.CardAlertDays;
        _timeText = settings.DefaultAlertTime.ToString("HH:mm", CultureInfo.InvariantCulture);
        _currency = settings.DefaultCurrency;
        _startWithWindows = settings.StartWithWindows;
        _closeToTray = settings.CloseToTray;
        _startMinimized = settings.StartMinimized;
        Brands = new ObservableCollection<string>(settings.CardBrands);

        AddBrandCommand = new RelayCommand(AddBrand, () => !string.IsNullOrWhiteSpace(NewBrand));
        RemoveBrandCommand = new RelayCommand(RemoveBrand, () => SelectedBrand is not null && Brands.Count > 1);
        RestoreBrandsCommand = new RelayCommand(() =>
        {
            Brands.Clear();
            foreach (var b in AppSettings.DefaultCardBrands) Brands.Add(b);
        });
        SaveCommand = new RelayCommand(Save);
    }

    public string[] Currencies => CurrencyList;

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

    /// <summary>Vuelve a calcular los textos dependientes del idioma.</summary>
    public void RefreshTexts()
    {
        Raise(nameof(DefaultAlertDaysText));
        Raise(nameof(CardAlertDaysText));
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
        Brands.Clear();
        foreach (var b in _settings.CardBrands) Brands.Add(b);
        SelectedBrand = null;
        StatusIsError = false;
        Status = "";
        RefreshTexts();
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
    public ICommand SaveCommand { get; }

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

        _settings.DefaultAlertDays = DefaultAlertDays;
        _settings.CardAlertDays = CardAlertDays;
        _settings.DefaultAlertTime = time;
        _settings.DefaultCurrency = string.IsNullOrWhiteSpace(Currency) ? "USD" : Currency.Trim().ToUpperInvariant();
        _settings.StartWithWindows = StartWithWindows;
        _settings.CloseToTray = CloseToTray;
        _settings.StartMinimized = StartMinimized;
        _settings.CardBrands = Brands.ToList();

        _onSaved();
        StatusIsError = false;
        Status = Loc.T("Settings_Saved");
    }
}

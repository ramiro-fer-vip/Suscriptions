using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.App.ViewModels;

public sealed class CardEditorViewModel : ObservableObject
{
    private readonly PaymentCard _original;
    private readonly bool _isNew;
    private readonly AppSettings _settings;

    private string _brand;
    private string _last4;
    private string _bank;
    private bool _isCredit;
    private int _month;
    private int _year;
    private bool _alertEnabled;
    private string _alertDaysText;
    private string _error = "";

    public CardEditorViewModel(PaymentCard? existing, AppSettings settings)
    {
        _isNew = existing is null;
        _original = existing is null ? new PaymentCard() : DataStore.Clone(existing);
        _settings = settings;

        _brand = string.IsNullOrWhiteSpace(_original.Brand) ? settings.CardBrands.FirstOrDefault() ?? "Visa" : _original.Brand;
        _last4 = _original.Last4;
        _bank = _original.Bank;
        _isCredit = _original.Kind == CardKind.Credit;
        _month = _original.ExpiryMonth;
        _year = _original.ExpiryYear;
        _alertEnabled = _original.AlertEnabled;
        _alertDaysText = _original.AlertDaysBefore?.ToString(CultureInfo.InvariantCulture) ?? "";

        Brands = settings.CardBrands.Contains(_brand, StringComparer.OrdinalIgnoreCase)
            ? settings.CardBrands.ToList()
            : settings.CardBrands.Append(_brand).ToList();
        Months = Enumerable.Range(1, 12).ToList();
        var first = Math.Min(DateTime.Today.Year - 1, _year);
        Years = Enumerable.Range(first, Math.Max(DateTime.Today.Year + 15, _year) - first + 1).ToList();

        SaveCommand = new RelayCommand(Save);
        CancelCommand = new RelayCommand(() => CloseRequested?.Invoke(false));
    }

    public PaymentCard? Result { get; private set; }
    public event Action<bool>? CloseRequested;

    public string WindowTitle => Loc.T(_isNew ? "Card_New" : "Card_Edit");
    public IReadOnlyList<string> Brands { get; }
    public IReadOnlyList<int> Months { get; }
    public IReadOnlyList<int> Years { get; }

    public string Brand { get => _brand; set => Set(ref _brand, value); }
    public string Last4 { get => _last4; set => Set(ref _last4, value); }
    public string Bank { get => _bank; set => Set(ref _bank, value); }
    // Solo IsChecked=true: el GroupName de WPF escribe false al desmarcar y no debe invertir el tipo.
    public bool IsCredit
    {
        get => _isCredit;
        set { if (value) SetCredit(true); }
    }
    public bool IsDebit
    {
        get => !_isCredit;
        set { if (value) SetCredit(false); }
    }

    private void SetCredit(bool credit)
    {
        if (_isCredit == credit) return;
        _isCredit = credit;
        Raise(nameof(IsCredit));
        Raise(nameof(IsDebit));
    }
    public int Month { get => _month; set => Set(ref _month, value); }
    public int Year { get => _year; set => Set(ref _year, value); }
    public bool AlertEnabled { get => _alertEnabled; set => Set(ref _alertEnabled, value); }
    public string AlertDaysText { get => _alertDaysText; set => Set(ref _alertDaysText, value); }
    public string AlertHint => Loc.T("Card_AlertHint", _settings.CardAlertDays);

    public string Error { get => _error; private set { if (Set(ref _error, value)) Raise(nameof(HasError)); } }
    public bool HasError => !string.IsNullOrEmpty(_error);

    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    private void Save()
    {
        var brand = Brand.Trim();
        if (brand.Length == 0) { Error = Loc.T("Err_CardBrand"); return; }

        var last4 = Last4.Trim();
        if (last4.Length != 4 || !last4.All(char.IsAsciiDigit))
        { Error = Loc.T("Err_CardLast4"); return; }

        int? alertDays = null;
        if (!string.IsNullOrWhiteSpace(AlertDaysText))
        {
            if (!int.TryParse(AlertDaysText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var d) || d < 0 || d > 365)
            { Error = Loc.T("Err_CardAlertDays"); return; }
            alertDays = d;
        }

        var card = _original;
        var expiryChanged = card.ExpiryMonth != Month || card.ExpiryYear != Year || card.AlertDaysBefore != alertDays;

        card.Brand = brand;
        card.Last4 = last4;
        card.Bank = Bank.Trim();
        card.Kind = IsCredit ? CardKind.Credit : CardKind.Debit;
        card.ExpiryMonth = Month;
        card.ExpiryYear = Year;
        card.AlertEnabled = AlertEnabled;
        card.AlertDaysBefore = alertDays;
        if (expiryChanged) card.FiredAlerts.Clear();

        Result = card;
        CloseRequested?.Invoke(true);
    }
}

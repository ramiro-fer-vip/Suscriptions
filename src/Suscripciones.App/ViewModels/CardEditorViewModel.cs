using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Suscripciones.App.Services;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.App.ViewModels;

public sealed class CardEditorViewModel : ObservableObject
{
    private readonly PaymentCard _original;
    private readonly bool _isNew;
    private readonly AppSettings _settings;
    private readonly DataStore _store;
    private readonly IDialogService _dialogs;
    private readonly string? _originalImage;

    private string _brand;
    private string _last4;
    private string _bank;
    private bool _isCredit;
    private int _month;
    private int _year;
    private bool _alertEnabled;
    private string _alertDaysText;
    private DateTime? _startDate;
    private DateTime? _startAlertDate;
    private string _startAlertMessage;
    private string? _imageFile;
    private BitmapSource? _imagePreview;
    private string _error = "";

    public CardEditorViewModel(PaymentCard? existing, AppSettings settings, DataStore store, IDialogService dialogs)
    {
        _isNew = existing is null;
        _original = existing is null ? new PaymentCard() : DataStore.Clone(existing);
        _settings = settings;
        _store = store;
        _dialogs = dialogs;
        _originalImage = _original.ImageFile;

        _brand = string.IsNullOrWhiteSpace(_original.Brand) ? settings.CardBrands.FirstOrDefault() ?? "Visa" : _original.Brand;
        _last4 = _original.Last4;
        _bank = _original.Bank;
        _isCredit = _original.Kind == CardKind.Credit;
        _month = _original.ExpiryMonth;
        _year = _original.ExpiryYear;
        _alertEnabled = _original.AlertEnabled;
        _alertDaysText = _original.AlertDaysBefore?.ToString(CultureInfo.InvariantCulture) ?? "";
        _startDate = _original.StartDate?.ToDateTime(TimeOnly.MinValue);
        _startAlertDate = (_original.StartAlertDate ?? _original.EffectiveStartAlertDate)?.ToDateTime(TimeOnly.MinValue);
        _startAlertMessage = _original.StartAlertMessage ?? "";
        _imageFile = _original.ImageFile;
        _imagePreview = ImageLoader.Load(_store.GetImagePath(_imageFile), 200);

        Brands = settings.CardBrands.Contains(_brand, StringComparer.OrdinalIgnoreCase)
            ? settings.CardBrands.ToList()
            : settings.CardBrands.Append(_brand).ToList();
        Months = Enumerable.Range(1, 12).ToList();
        var first = Math.Min(DateTime.Today.Year - 1, _year);
        Years = Enumerable.Range(first, Math.Max(DateTime.Today.Year + 15, _year) - first + 1).ToList();

        PickImageCommand = new RelayCommand(PickImage);
        AdjustImageCommand = new RelayCommand(AdjustImage, () => HasImage);
        RemoveImageCommand = new RelayCommand(RemoveImage, () => HasImage);
        SaveCommand = new RelayCommand(Save);
        CancelCommand = new RelayCommand(Cancel);
    }

    public PaymentCard? Result { get; private set; }
    public event Action<bool>? CloseRequested;

    public string WindowTitle => Loc.T(_isNew ? "Card_New" : "Card_Edit");
    public IReadOnlyList<string> Brands { get; }
    public IReadOnlyList<int> Months { get; }
    public IReadOnlyList<int> Years { get; }

    public string Brand { get => _brand; set { if (Set(ref _brand, value)) Raise(nameof(Initial)); } }
    public string Initial => string.IsNullOrWhiteSpace(Brand) ? "?" : Brand.Trim()[..1].ToUpperInvariant();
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

    public DateTime? StartDate
    {
        get => _startDate;
        set
        {
            if (!Set(ref _startDate, value)) return;
            if (value is { } d)
                StartAlertDate = d.AddMonths(PaymentCard.StartAlertMonths);
        }
    }

    public DateTime? StartAlertDate
    {
        get => _startAlertDate;
        set => Set(ref _startAlertDate, value);
    }

    public string StartAlertMessage { get => _startAlertMessage; set => Set(ref _startAlertMessage, value); }

    public BitmapSource? ImagePreview
    {
        get => _imagePreview;
        private set { if (Set(ref _imagePreview, value)) Raise(nameof(HasImage)); }
    }
    public bool HasImage => _imagePreview is not null;

    public string Error { get => _error; private set { if (Set(ref _error, value)) Raise(nameof(HasError)); } }
    public bool HasError => !string.IsNullOrEmpty(_error);

    public ICommand PickImageCommand { get; }
    public ICommand AdjustImageCommand { get; }
    public ICommand RemoveImageCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    private void PickImage()
    {
        var path = _dialogs.PickImage();
        if (path is null) return;
        ApplyCroppedImage(path);
    }

    private void AdjustImage()
    {
        var path = _store.GetImagePath(_imageFile);
        if (path is null) return;
        ApplyCroppedImage(path);
    }

    private void ApplyCroppedImage(string sourcePath)
    {
        var cropped = _dialogs.CropImage(sourcePath);
        if (cropped is null) return;

        try
        {
            var imported = _store.ImportImage(cropped);
            DiscardPendingImage();
            _imageFile = imported;
            ImagePreview = ImageLoader.Load(_store.GetImagePath(imported), 200);
            if (ImagePreview is null)
            {
                _store.DeleteImage(imported);
                _imageFile = _originalImage;
                ImagePreview = ImageLoader.Load(_store.GetImagePath(_imageFile), 200);
                Error = Loc.T("Err_ImageRead");
            }
            else
            {
                Error = "";
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.IO.IOException or UnauthorizedAccessException)
        {
            Error = ex is InvalidOperationException ? ex.Message : Loc.T("Err_ImageCopy", ex.Message);
        }
        finally
        {
            if (!string.Equals(cropped, sourcePath, StringComparison.OrdinalIgnoreCase))
            {
                try { System.IO.File.Delete(cropped); } catch (System.IO.IOException) { }
            }
        }
        Raise(nameof(HasImage));
    }

    private void RemoveImage()
    {
        DiscardPendingImage();
        _imageFile = null;
        ImagePreview = null;
    }

    private void DiscardPendingImage()
    {
        if (_imageFile is not null && _imageFile != _originalImage)
            _store.DeleteImage(_imageFile);
    }

    private void Cancel()
    {
        DiscardPendingImage();
        CloseRequested?.Invoke(false);
    }

    /// <summary>Se llama si la ventana se cierra sin pulsar Guardar.</summary>
    public void OnWindowClosed()
    {
        if (Result is null) DiscardPendingImage();
    }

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
        DateOnly? start = StartDate is { } sd ? DateOnly.FromDateTime(sd) : null;
        DateOnly? startAlert = StartAlertDate is { } ad ? DateOnly.FromDateTime(ad) : start?.AddMonths(PaymentCard.StartAlertMonths);
        var startMessage = StartAlertMessage.Trim();

        var expiryChanged = card.ExpiryMonth != Month || card.ExpiryYear != Year || card.AlertDaysBefore != alertDays;
        var startChanged = card.StartDate != start || card.StartAlertDate != startAlert ||
                           !string.Equals(card.StartAlertMessage ?? "", startMessage, StringComparison.Ordinal);

        card.Brand = brand;
        card.Last4 = last4;
        card.Bank = Bank.Trim();
        card.Kind = IsCredit ? CardKind.Credit : CardKind.Debit;
        card.ExpiryMonth = Month;
        card.ExpiryYear = Year;
        card.AlertEnabled = AlertEnabled;
        card.AlertDaysBefore = alertDays;
        card.StartDate = start;
        card.StartAlertDate = startAlert;
        card.StartAlertMessage = startMessage;
        card.ImageFile = _imageFile;
        if (expiryChanged || startChanged) card.FiredAlerts.Clear();

        if (_originalImage is not null && _originalImage != _imageFile)
            _store.DeleteImage(_originalImage);

        Result = card;
        CloseRequested?.Invoke(true);
    }
}

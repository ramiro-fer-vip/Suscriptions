using System;
using System.Globalization;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Suscripciones.App.Services;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.App.ViewModels;

public sealed class CertificateEditorViewModel : ObservableObject
{
    private readonly Certificate _original;
    private readonly bool _isNew;
    private readonly AppSettings _settings;
    private readonly DataStore _store;
    private readonly IDialogService _dialogs;
    private readonly string? _originalImage;

    private string _name;
    private string _issuer;
    private DateTime? _expiryDate;
    private bool _alertEnabled;
    private string _alertDaysText;
    private string _notes;
    private string? _imageFile;
    private BitmapSource? _imagePreview;
    private string _error = "";

    public CertificateEditorViewModel(Certificate? existing, AppSettings settings, DataStore store, IDialogService dialogs)
    {
        _isNew = existing is null;
        _original = existing is null ? new Certificate() : DataStore.Clone(existing);
        _settings = settings;
        _store = store;
        _dialogs = dialogs;
        _originalImage = _original.ImageFile;

        _name = _original.Name;
        _issuer = _original.Issuer;
        _expiryDate = _original.ExpiryDate.ToDateTime(TimeOnly.MinValue);
        _alertEnabled = _original.AlertEnabled;
        _alertDaysText = _original.AlertDaysBefore?.ToString(CultureInfo.InvariantCulture) ?? "";
        _notes = _original.Notes;
        _imageFile = _original.ImageFile;
        _imagePreview = ImageLoader.Load(_store.GetImagePath(_imageFile), 200);

        PickImageCommand = new RelayCommand(PickImage);
        AdjustImageCommand = new RelayCommand(AdjustImage, () => HasImage);
        RemoveImageCommand = new RelayCommand(RemoveImage, () => HasImage);
        SaveCommand = new RelayCommand(Save);
        CancelCommand = new RelayCommand(Cancel);
    }

    public Certificate? Result { get; private set; }
    public event Action<bool>? CloseRequested;

    public string WindowTitle => Loc.T(_isNew ? "Cert_New" : "Cert_Edit");
    public string Name { get => _name; set { if (Set(ref _name, value)) Raise(nameof(Initial)); } }
    public string Initial => string.IsNullOrWhiteSpace(Name) ? "?" : Name.Trim()[..1].ToUpperInvariant();
    public string Issuer { get => _issuer; set => Set(ref _issuer, value); }
    public DateTime? ExpiryDate { get => _expiryDate; set => Set(ref _expiryDate, value); }
    public bool AlertEnabled { get => _alertEnabled; set => Set(ref _alertEnabled, value); }
    public string AlertDaysText { get => _alertDaysText; set => Set(ref _alertDaysText, value); }
    public string AlertHint => Loc.T("Cert_AlertHint", _settings.CertificateAlertDays);
    public string Notes { get => _notes; set => Set(ref _notes, value); }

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

    public void OnWindowClosed()
    {
        if (Result is null) DiscardPendingImage();
    }

    private void Save()
    {
        var name = Name.Trim();
        if (name.Length == 0) { Error = Loc.T("Err_CertName"); return; }
        if (ExpiryDate is null) { Error = Loc.T("Err_CertExpiry"); return; }

        int? alertDays = null;
        if (!string.IsNullOrWhiteSpace(AlertDaysText))
        {
            if (!int.TryParse(AlertDaysText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var d) || d < 0 || d > 365)
            { Error = Loc.T("Err_CertAlertDays"); return; }
            alertDays = d;
        }

        var cert = _original;
        var expiry = DateOnly.FromDateTime(ExpiryDate.Value);
        var expiryChanged = cert.ExpiryDate != expiry || cert.AlertDaysBefore != alertDays;

        cert.Name = name;
        cert.Issuer = Issuer.Trim();
        cert.ExpiryDate = expiry;
        cert.AlertEnabled = AlertEnabled;
        cert.AlertDaysBefore = alertDays;
        cert.Notes = Notes.Trim();
        cert.ImageFile = _imageFile;
        if (expiryChanged) cert.FiredAlerts.Clear();

        if (_originalImage is not null && _originalImage != _imageFile)
            _store.DeleteImage(_originalImage);

        Result = cert;
        CloseRequested?.Invoke(true);
    }
}

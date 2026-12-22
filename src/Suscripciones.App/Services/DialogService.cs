using System;
using System.Windows;
using System.Windows.Markup;
using Microsoft.Win32;
using Suscripciones.App.ViewModels;
using Suscripciones.App.Views;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.App.Services;

public sealed class DialogService : IDialogService
{
    private readonly DataStore _store;
    private AppData? _data;

    public DialogService(DataStore store) => _store = store;

    public void Attach(AppData data) => _data = data;

    private static Window? Owner
    {
        get
        {
            var main = System.Windows.Application.Current?.MainWindow;
            return main is { IsVisible: true } ? main : null;
        }
    }

    private static void Place(Window window)
    {
        window.Language = XmlLanguage.GetLanguage(Loc.Culture.IetfLanguageTag);
        var owner = Owner;
        if (owner is not null)
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            window.ShowInTaskbar = true;
        }
    }

    public Subscription? EditSubscription(Subscription? existing)
    {
        var data = _data ?? throw new InvalidOperationException("DialogService no está enlazado a los datos.");
        var vm = new SubscriptionEditorViewModel(existing, data, _store, this);
        var window = new SubscriptionEditorWindow(vm);
        Place(window);
        return window.ShowDialog() == true ? vm.Result : null;
    }

    public PaymentCard? EditCard(PaymentCard? existing)
    {
        var data = _data ?? throw new InvalidOperationException("DialogService no está enlazado a los datos.");
        var vm = new CardEditorViewModel(existing, data.Settings, _store, this);
        var window = new CardEditorWindow(vm);
        Place(window);
        return window.ShowDialog() == true ? vm.Result : null;
    }

    public Certificate? EditCertificate(Certificate? existing)
    {
        var data = _data ?? throw new InvalidOperationException("DialogService no está enlazado a los datos.");
        var vm = new CertificateEditorViewModel(existing, data.Settings, _store, this);
        var window = new CertificateEditorWindow(vm);
        Place(window);
        return window.ShowDialog() == true ? vm.Result : null;
    }

    private static Window? ActiveWindow
    {
        get
        {
            var app = System.Windows.Application.Current;
            if (app is null) return null;
            foreach (Window w in app.Windows)
                if (w.IsActive) return w;
            return Owner;
        }
    }

    public bool Confirm(string title, string message)
    {
        var owner = ActiveWindow;
        var result = owner is null
            ? System.Windows.MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
            : System.Windows.MessageBox.Show(owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        return result == MessageBoxResult.Yes;
    }

    public void ShowError(string title, string message)
    {
        var owner = ActiveWindow;
        if (owner is null)
            System.Windows.MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
        else
            System.Windows.MessageBox.Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Error);
    }

    public void ShowInfo(string title, string message)
    {
        var owner = ActiveWindow;
        if (owner is null)
            System.Windows.MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        else
            System.Windows.MessageBox.Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    public string? PickImage()
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc.T("Dlg_PickImage"),
            Filter = Loc.T("Dlg_ImageFilter") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.ico|" + Loc.T("Dlg_AllFiles") + "|*.*",
            CheckFileExists = true
        };
        var owner = ActiveWindow;
        var ok = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return ok == true ? dialog.FileName : null;
    }

    public string? CropImage(string sourcePath)
    {
        var source = ImagePng.LoadFull(sourcePath);
        if (source is null) return null;

        var vm = new ImageCropViewModel(source);
        var window = new ImageCropWindow(vm);
        Place(window);
        if (window.ShowDialog() != true) return null;

        var temp = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "susc-crop-" + System.Guid.NewGuid().ToString("N") + ".png");
        try
        {
            ImagePng.Save(vm.RenderResult(), temp);
            return temp;
        }
        catch
        {
            try { if (System.IO.File.Exists(temp)) System.IO.File.Delete(temp); } catch (System.IO.IOException) { }
            return null;
        }
    }

    public string? PickExportPath()
    {
        var dialog = new SaveFileDialog
        {
            Title = Loc.T("Dlg_ExportTitle"),
            Filter = Loc.T("Dlg_ExportFilter"),
            FileName = $"Suscripciones-{DateTime.Now:yyyyMMdd-HHmm}",
            AddExtension = true,
            DefaultExt = ".zip",
            OverwritePrompt = true
        };
        var owner = ActiveWindow;
        var ok = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return ok == true ? dialog.FileName : null;
    }

    public string? PickImportPath()
    {
        var dialog = new OpenFileDialog
        {
            Title = Loc.T("Dlg_ImportTitle"),
            Filter = Loc.T("Dlg_ImportFilter"),
            CheckFileExists = true
        };
        var owner = ActiveWindow;
        var ok = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return ok == true ? dialog.FileName : null;
    }
}
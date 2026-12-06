using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;
using Suscripciones.App.Services;
using Suscripciones.App.ViewModels;
using Suscripciones.App.Views;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Services;

namespace Suscripciones.App;

public partial class App : System.Windows.Application
{
    private SingleInstance? _single;
    private TrayService? _tray;
    private MainViewModel? _viewModel;
    private MainWindow? _window;
    private DispatcherTimer? _timer;
    private DataStore? _store;
    private bool _manualCheckRaisedNotice;

    /// <summary>true cuando el usuario eligió Salir: entonces cerrar la ventana sí termina la app.</summary>
    public static bool IsExiting { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _single = new SingleInstance();
        if (!_single.IsFirstInstance)
        {
            _single.SignalExisting();
            _single.Dispose();
            _single = null;
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnUnhandledException;

        _store = new DataStore(DataStore.DefaultDirectory);
        var dialogs = new DialogService(_store);
        _viewModel = new MainViewModel(_store, dialogs);
        dialogs.Attach(_viewModel.Data);
        Loc.LanguageChanged += () => Dispatcher.BeginInvoke(ApplyLanguage);
        ApplyLanguage(); // cultura de números/fechas y Language de WPF según el idioma elegido

        _window = new MainWindow(_viewModel);
        _window.Language = XmlLanguage.GetLanguage(Loc.Culture.IetfLanguageTag);
        _window.Closed += (_, _) => ExitApplication();

        _tray = new TrayService();
        _tray.ShowRequested += ShowMainWindow;
        _tray.AddSubscriptionRequested += () =>
        {
            ShowMainWindow();
            _viewModel.NavigateCommand.Execute("0");
            _viewModel.AddSubscriptionCommand.Execute(null);
        };
        _tray.CheckAlertsRequested += CheckFromTray;
        _tray.ExitRequested += ExitApplication;

        _viewModel.StatusUpdated += _tray.SetStatus;
        _viewModel.NoticesRaised += OnNoticesRaised;
        _viewModel.SettingsApplied += OnSettingsApplied;
        ThemeService.Apply(this, _viewModel.Data.Settings);
        _viewModel.Refresh(); // fija el texto inicial del icono de la bandeja

        StartupManager.Apply(_viewModel.Data.Settings.StartWithWindows);
        _single.Listen(() => Dispatcher.BeginInvoke(ShowMainWindow));

        // Comprobación periódica de avisos mientras la app corre en segundo plano.
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _timer.Tick += (_, _) => _viewModel.RunAlertCheck();
        _timer.Start();

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.TimeChanged += OnTimeChanged;

        var launchedByStartup = e.Args.Contains("--background", StringComparer.OrdinalIgnoreCase);
        var startHidden = launchedByStartup && _viewModel.Data.Settings.StartMinimized;
        if (!startHidden) ShowMainWindow();

        // Primer chequeo al arrancar (avisos pendientes de cuando la app estaba cerrada).
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => _viewModel.RunAlertCheck());
    }

    /// <summary>Aplica la cultura del idioma elegido a los hilos, las ventanas abiertas y el menú de la bandeja.</summary>
    private void ApplyLanguage()
    {
        var culture = Loc.Culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        var lang = XmlLanguage.GetLanguage(culture.IetfLanguageTag);
        foreach (Window w in Windows) w.Language = lang;
        _tray?.UpdateTexts();
    }

    private void OnSettingsApplied()
    {
        if (_viewModel is null) return;
        StartupManager.Apply(_viewModel.Data.Settings.StartWithWindows);
        if (_window is not null)
            _window.ApplyThemePreservingSettingsScroll(_viewModel.Data.Settings);
        else
            ThemeService.Apply(this, _viewModel.Data.Settings);
    }

    private void ShowMainWindow() => _window?.ShowAndActivate();

    private void CheckFromTray()
    {
        if (_viewModel is null) return;
        _manualCheckRaisedNotice = false;
        _viewModel.RunAlertCheck(force: true);
        if (!_manualCheckRaisedNotice)
            _tray?.Notify(Loc.T("Tray_CheckDone"), Loc.T("Tray_CheckNone"));
    }

    private void OnNoticesRaised(IReadOnlyList<AlertNotice> notices)
    {
        _manualCheckRaisedNotice = true;
        if (_tray is null) return;

        if (notices.Count <= 3)
        {
            foreach (var n in notices) _tray.Notify(n.Title, n.Message);
        }
        else
        {
            _tray.Notify(Loc.T("Tray_NewNotices", notices.Count),
                string.Join("\n", notices.Take(3).Select(n => n.Message)) + "\n…");
        }
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            Dispatcher.BeginInvoke(() => _viewModel?.RunAlertCheck());
    }

    private void OnTimeChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() => _viewModel?.RunAlertCheck(force: true));

    private void ExitApplication()
    {
        if (IsExiting) return;
        IsExiting = true;

        _timer?.Stop();
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.TimeChanged -= OnTimeChanged;
        _tray?.Dispose();
        _tray = null;
        _single?.Dispose();
        _single = null;
        Shutdown();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        IsExiting = true; // cierre de sesión / apagado de Windows: no ocultar en la bandeja
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _single?.Dispose();
        base.OnExit(e);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            var dir = _store?.DataDirectory ?? DataStore.DefaultDirectory;
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "error.log"), $"[{DateTime.Now:O}] {e.Exception}\n\n");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        System.Windows.MessageBox.Show(
            Loc.T("Err_Unexpected", e.Exception.Message),
            Loc.T("App_Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}

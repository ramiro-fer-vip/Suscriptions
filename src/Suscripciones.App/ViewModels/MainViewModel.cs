using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using Suscripciones.App.Services;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.App.ViewModels;

public enum SubscriptionFilter
{
    All,
    Automatic,
    Stopped,
    Soon,
    Expired
}

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly DataStore _store;
    private readonly IDialogService _dialogs;
    private DateOnly _lastRefreshDay;

    private int _pageIndex;
    private string _searchText = "";
    private FilterOption _filter;
    private CardFilterOption _cardFilter = new(CardFilterKind.All);

    public MainViewModel(DataStore store, IDialogService dialogs)
    {
        _store = store;
        _dialogs = dialogs;
        Data = store.Load();

        // El idioma se aplica antes de construir cualquier texto ("auto" = idioma de Windows).
        Loc.SetLanguage(Data.Settings.Language);
        Loc.LanguageChanged += OnLanguageChanged;

        _filterOptions = BuildFilterOptions();
        _filter = _filterOptions[0];
        _languageOptions = BuildLanguageOptions();

        SubscriptionsView = CollectionViewSource.GetDefaultView(Subscriptions);
        SubscriptionsView.SortDescriptions.Add(new SortDescription(nameof(SubscriptionItemViewModel.IsExpired), ListSortDirection.Ascending));
        SubscriptionsView.SortDescriptions.Add(new SortDescription(nameof(SubscriptionItemViewModel.DueDate), ListSortDirection.Ascending));
        SubscriptionsView.Filter = FilterSubscription;

        Settings = new SettingsViewModel(Data.Settings, OnSettingsSaved, PreviewTheme);

        AddSubscriptionCommand = new RelayCommand(AddSubscription);
        EditSubscriptionCommand = new RelayCommand(p => EditSubscription(p as SubscriptionItemViewModel));
        DeleteSubscriptionCommand = new RelayCommand(p => DeleteSubscription(p as SubscriptionItemViewModel));
        ToggleRenewalCommand = new RelayCommand(p => ToggleRenewal(p as SubscriptionItemViewModel));
        AddCardCommand = new RelayCommand(AddCard);
        EditCardCommand = new RelayCommand(p => EditCard(p as CardItemViewModel));
        DeleteCardCommand = new RelayCommand(p => DeleteCard(p as CardItemViewModel));
        AddCertificateCommand = new RelayCommand(AddCertificate);
        EditCertificateCommand = new RelayCommand(p => EditCertificate(p as CertificateItemViewModel));
        DeleteCertificateCommand = new RelayCommand(p => DeleteCertificate(p as CertificateItemViewModel));
        CheckAlertsCommand = new RelayCommand(() => RunAlertCheck(force: true));
        ClearLogCommand = new RelayCommand(() =>
        {
            Data.AlertLog.Clear();
            SaveData();
            Refresh();
        });
        OpenDataFolderCommand = new RelayCommand(OpenDataFolder);
        ExportDataCommand = new RelayCommand(ExportData);
        ImportDataCommand = new RelayCommand(ImportData);
        OpenLinkCommand = new RelayCommand(p => OpenLink(p as SubscriptionLink));
        NavigateCommand = new RelayCommand(p =>
        {
            if (p is string s && int.TryParse(s, out var i)) PageIndex = i;
        });

        RollForwardAll();
        Refresh();
    }

    public AppData Data { get; }
    public SettingsViewModel Settings { get; }

    /// <summary>Se dispara cuando hay avisos nuevos que mostrar al usuario.</summary>
    public event Action<IReadOnlyList<AlertNotice>>? NoticesRaised;

    /// <summary>Texto resumen para el icono de la bandeja.</summary>
    public event Action<string>? StatusUpdated;

    /// <summary>Se dispara cuando cambian los ajustes (inicio con Windows, etc.).</summary>
    public event Action? SettingsApplied;

    // --- Colecciones -------------------------------------------------------------------------------
    public ObservableCollection<SubscriptionItemViewModel> Subscriptions { get; } = new();
    public ICollectionView SubscriptionsView { get; }
    public ObservableCollection<CardItemViewModel> Cards { get; } = new();
    public ObservableCollection<CertificateItemViewModel> Certificates { get; } = new();
    public ObservableCollection<CardFilterOption> CardFilterOptions { get; } = new();
    public ObservableCollection<UpcomingItem> Upcoming { get; } = new();
    public ObservableCollection<AlertLogItem> AlertLog { get; } = new();
    public ObservableCollection<AttentionItem> Attention { get; } = new();
    public IReadOnlyList<FilterOption> FilterOptions => _filterOptions;

    private readonly IReadOnlyList<FilterOption> _filterOptions;
    private IReadOnlyList<LanguageOption> _languageOptions;

    private static IReadOnlyList<FilterOption> BuildFilterOptions()
    {
        var options = new[]
        {
            new FilterOption(SubscriptionFilter.All),
            new FilterOption(SubscriptionFilter.Automatic),
            new FilterOption(SubscriptionFilter.Stopped),
            new FilterOption(SubscriptionFilter.Soon),
            new FilterOption(SubscriptionFilter.Expired)
        };
        TranslateFilterOptions(options);
        return options;
    }

    // Las opciones son las mismas instancias (solo cambia su texto) para no perder la selección del ComboBox.
    private static void TranslateFilterOptions(IEnumerable<FilterOption> options)
    {
        foreach (var o in options)
            o.Label = Loc.T(o.Value switch
            {
                SubscriptionFilter.All => "Filter_All",
                SubscriptionFilter.Automatic => "Renewal_Auto",
                SubscriptionFilter.Stopped => "Renewal_Stopped",
                SubscriptionFilter.Soon => "Filter_Soon",
                _ => "Filter_Finished"
            });
    }

    // --- Idioma ------------------------------------------------------------------------------------
    /// <summary>Opciones del selector de bandera: automático + los 5 idiomas.</summary>
    public IReadOnlyList<LanguageOption> LanguageOptions => _languageOptions;

    /// <summary>Código del idioma efectivo; determina la bandera que se muestra en la barra superior.</summary>
    public string CurrentFlag => Loc.Language;

    public string LanguageTooltip =>
        Loc.T("Lang_Tooltip") + ": " +
        (IsAutoLanguage ? Loc.T("Lang_AutoNamed", Loc.NativeName(Loc.Language)) : Loc.NativeName(Loc.Language));

    private bool IsAutoLanguage =>
        string.IsNullOrWhiteSpace(Data.Settings.Language) || Data.Settings.Language.Equals(Loc.Auto, StringComparison.OrdinalIgnoreCase);

    private IReadOnlyList<LanguageOption> BuildLanguageOptions()
    {
        var list = new List<LanguageOption>
        {
            new(Loc.Auto, Loc.T("Lang_AutoNamed", Loc.NativeName(Loc.DetectedLanguage)), Loc.DetectedLanguage, IsAutoLanguage, true)
        };
        foreach (var l in Loc.Supported)
            list.Add(new LanguageOption(l.Code, l.NativeName, l.Code, !IsAutoLanguage && Loc.Language == l.Code, false));
        return list;
    }

    /// <summary>Elige un idioma ("auto" para detectarlo del sistema), lo guarda y actualiza toda la interfaz.</summary>
    public void SelectLanguage(string code)
    {
        Data.Settings.Language = string.IsNullOrWhiteSpace(code) ? Loc.Auto : code;
        var before = Loc.Language;
        Loc.SetLanguage(Data.Settings.Language);
        SaveData();
        // Si el idioma efectivo no cambió (p. ej. de "auto" a su mismo idioma) igual hay que refrescar el selector.
        if (Loc.Language == before) OnLanguageChanged();
    }

    /// <summary>Deja de escuchar los cambios de idioma (el evento es estático).</summary>
    public void Dispose() => Loc.LanguageChanged -= OnLanguageChanged;

    private void OnLanguageChanged()
    {
        TranslateFilterOptions(_filterOptions);
        _languageOptions = BuildLanguageOptions();

        Raise(nameof(LanguageOptions));
        Raise(nameof(CurrentFlag));
        Raise(nameof(LanguageTooltip));
        Settings.RefreshTexts();
        Refresh();
    }

    // --- Navegación --------------------------------------------------------------------------------
    public int PageIndex
    {
        get => _pageIndex;
        set
        {
            if (!Set(ref _pageIndex, value)) return;
            Raise(nameof(IsSubscriptionsPage));
            Raise(nameof(IsCardsPage));
            Raise(nameof(IsCertificatesPage));
            Raise(nameof(IsAlertsPage));
            Raise(nameof(IsAttentionPage));
            Raise(nameof(IsStatsPage));
            Raise(nameof(IsSettingsPage));
        }
    }
    public bool IsSubscriptionsPage { get => PageIndex == 0; set { if (value) PageIndex = 0; } }
    public bool IsCardsPage { get => PageIndex == 1; set { if (value) PageIndex = 1; } }
    public bool IsCertificatesPage { get => PageIndex == 2; set { if (value) PageIndex = 2; } }
    public bool IsAlertsPage { get => PageIndex == 3; set { if (value) PageIndex = 3; } }
    public bool IsAttentionPage { get => PageIndex == 4; set { if (value) PageIndex = 4; } }
    public bool IsStatsPage { get => PageIndex == 5; set { if (value) PageIndex = 5; } }
    public bool IsSettingsPage { get => PageIndex == 6; set { if (value) PageIndex = 6; } }

    // --- Filtros -----------------------------------------------------------------------------------
    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value)) SubscriptionsView.Refresh(); }
    }

    public FilterOption Filter
    {
        get => _filter;
        set { if (value is not null && Set(ref _filter, value)) SubscriptionsView.Refresh(); }
    }

    public CardFilterOption CardFilter
    {
        get => _cardFilter;
        set { if (value is not null && Set(ref _cardFilter, value)) SubscriptionsView.Refresh(); }
    }

    // --- Resumen -----------------------------------------------------------------------------------
    public string MonthlyTotalText { get; private set; } = "—";
    public string MonthlyBreakdownText { get; private set; } = "";
    public string ActiveCountText { get; private set; } = "0";
    public string NextDueText { get; private set; } = "—";
    public string NextDueDetail { get; private set; } = "";
    public bool HasSubscriptions => Subscriptions.Count > 0;
    public bool NoSubscriptions => Subscriptions.Count == 0;
    public bool HasCards => Cards.Count > 0;
    public bool NoCards => Cards.Count == 0;
    public bool HasCertificates => Certificates.Count > 0;
    public bool NoCertificates => Certificates.Count == 0;
    public bool HasUpcoming => Upcoming.Count > 0;
    public bool HasLog => AlertLog.Count > 0;
    public bool HasAttention => Attention.Count > 0;
    public bool NoAttention => Attention.Count == 0;

    // --- Estadísticas ------------------------------------------------------------------------------
    public string StatsPrevMonthMonthlyTitle { get; private set; } = "";
    public string StatsPrevMonthMonthlyText { get; private set; } = "—";
    public string StatsNextMonthMonthlyTitle { get; private set; } = "";
    public string StatsNextMonthMonthlyText { get; private set; } = "—";
    public string StatsAveragePastText { get; private set; } = "—";
    public string StatsPrevMonthAnnualTitle { get; private set; } = "";
    public string StatsPrevMonthAnnualText { get; private set; } = "—";
    public bool StatsHasPrevMonthAnnual { get; private set; }
    public string StatsYearPastAnnualText { get; private set; } = "—";
    public bool StatsHasUpcomingAnnual { get; private set; }
    public bool StatsNoUpcomingAnnual { get; private set; } = true;
    public ObservableCollection<StatsMonthGroupItem> StatsUpcomingAnnualGroups { get; } = new();

    // --- Comandos ----------------------------------------------------------------------------------
    public ICommand AddSubscriptionCommand { get; }
    public ICommand EditSubscriptionCommand { get; }
    public ICommand DeleteSubscriptionCommand { get; }
    public ICommand ToggleRenewalCommand { get; }
    public ICommand AddCardCommand { get; }
    public ICommand EditCardCommand { get; }
    public ICommand DeleteCardCommand { get; }
    public ICommand AddCertificateCommand { get; }
    public ICommand EditCertificateCommand { get; }
    public ICommand DeleteCertificateCommand { get; }
    public ICommand CheckAlertsCommand { get; }
    public ICommand ClearLogCommand { get; }
    public ICommand OpenDataFolderCommand { get; }
    public ICommand ExportDataCommand { get; }
    public ICommand ImportDataCommand { get; }
    public ICommand OpenLinkCommand { get; }
    public ICommand NavigateCommand { get; }

    // --- Avisos y fechas ---------------------------------------------------------------------------
    /// <summary>Renueva fechas vencidas y emite los avisos pendientes. Lo llama el temporizador en segundo plano.</summary>
    public void RunAlertCheck(bool force = false)
    {
        var now = DateTime.Now;
        var changed = RollForwardAll();

        var notices = AlertEngine.Collect(Data, now);
        foreach (var notice in notices) AlertEngine.MarkFired(Data, notice, now);

        if (changed || notices.Count > 0) SaveData();

        var newDay = DateOnly.FromDateTime(now) != _lastRefreshDay;
        if (changed || notices.Count > 0 || newDay || force) Refresh();

        if (notices.Count > 0) NoticesRaised?.Invoke(notices);
    }

    private bool RollForwardAll()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var changed = false;
        foreach (var s in Data.Subscriptions) changed |= s.RollForward(today);
        return changed;
    }

    // --- Suscripciones -----------------------------------------------------------------------------
    private void AddSubscription()
    {
        var created = _dialogs.EditSubscription(null);
        if (created is null) return;

        Data.Subscriptions.Add(created);
        AfterDataChanged();
    }

    private void EditSubscription(SubscriptionItemViewModel? item)
    {
        if (item is null) return;
        var edited = _dialogs.EditSubscription(item.Model);
        if (edited is null) return;

        var index = Data.Subscriptions.FindIndex(s => s.Id == item.Id);
        if (index >= 0) Data.Subscriptions[index] = edited;
        AfterDataChanged();
    }

    private void DeleteSubscription(SubscriptionItemViewModel? item)
    {
        if (item is null) return;
        if (!_dialogs.Confirm(Loc.T("Dlg_DeleteSubTitle"), Loc.T("Dlg_DeleteSubMsg", item.ServiceName))) return;

        Data.Subscriptions.RemoveAll(s => s.Id == item.Id);
        _store.DeleteImage(item.Model.ImageFile);
        AfterDataChanged();
    }

    private void ToggleRenewal(SubscriptionItemViewModel? item)
    {
        if (item is null || !item.CanToggleRenewal) return;
        var s = item.Model;
        s.Renewal = s.Renewal == RenewalMode.Automatic ? RenewalMode.Stopped : RenewalMode.Automatic;
        s.FiredAlerts.Clear();
        AfterDataChanged();
    }

    // --- Tarjetas ----------------------------------------------------------------------------------
    private void AddCard()
    {
        var created = _dialogs.EditCard(null);
        if (created is null) return;

        RegisterBrand(created.Brand);
        Data.Cards.Add(created);
        AfterDataChanged();
    }

    private void EditCard(CardItemViewModel? item)
    {
        if (item is null) return;
        var edited = _dialogs.EditCard(item.Model);
        if (edited is null) return;

        RegisterBrand(edited.Brand);
        var index = Data.Cards.FindIndex(c => c.Id == item.Model.Id);
        if (index >= 0) Data.Cards[index] = edited;
        AfterDataChanged();
    }

    private void DeleteCard(CardItemViewModel? item)
    {
        if (item is null) return;
        var used = Data.Subscriptions.Count(s => s.CardId == item.Model.Id);
        var extra = used > 0 ? "\n\n" + Loc.T("Dlg_DeleteCardUsed", used) : "";
        if (!_dialogs.Confirm(Loc.T("Dlg_DeleteCardTitle"), Loc.T("Dlg_DeleteCardMsg", item.Title) + extra)) return;

        foreach (var s in Data.Subscriptions.Where(s => s.CardId == item.Model.Id)) s.CardId = null;
        Data.Cards.RemoveAll(c => c.Id == item.Model.Id);
        _store.DeleteImage(item.Model.ImageFile);
        AfterDataChanged();
    }

    // --- Certificados ------------------------------------------------------------------------------
    private void AddCertificate()
    {
        var created = _dialogs.EditCertificate(null);
        if (created is null) return;
        Data.Certificates.Add(created);
        AfterDataChanged();
    }

    private void EditCertificate(CertificateItemViewModel? item)
    {
        if (item is null) return;
        var edited = _dialogs.EditCertificate(item.Model);
        if (edited is null) return;
        var index = Data.Certificates.FindIndex(c => c.Id == item.Model.Id);
        if (index >= 0) Data.Certificates[index] = edited;
        AfterDataChanged();
    }

    private void DeleteCertificate(CertificateItemViewModel? item)
    {
        if (item is null) return;
        if (!_dialogs.Confirm(Loc.T("Dlg_DeleteCertTitle"), Loc.T("Dlg_DeleteCertMsg", item.Title))) return;
        Data.Certificates.RemoveAll(c => c.Id == item.Model.Id);
        _store.DeleteImage(item.Model.ImageFile);
        AfterDataChanged();
    }

    private void RegisterBrand(string brand)
    {
        if (!Data.Settings.CardBrands.Contains(brand, StringComparer.OrdinalIgnoreCase))
        {
            Data.Settings.CardBrands.Add(brand);
            Settings.Brands.Add(brand);
        }
    }

    // --- Ajustes -----------------------------------------------------------------------------------
    private void PreviewTheme()
    {
        // ThemeId / temas personalizados ya están en Data.Settings; persistir como el idioma.
        SettingsApplied?.Invoke();
        SaveData();
    }

    private void OnSettingsSaved()
    {
        SaveData();
        SettingsApplied?.Invoke();
        RunAlertCheck(force: true);
    }

    private void OpenDataFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_store.DataDirectory}\"") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception)
        {
            _dialogs.ShowError(Loc.T("Dlg_OpenFolderFail"), ex.Message);
        }
    }

    private void ExportData()
    {
        var path = _dialogs.PickExportPath();
        if (path is null) return;
        try
        {
            _store.ExportBackup(Data, path);
            _dialogs.ShowInfo(Loc.T("Dlg_ExportOkTitle"), Loc.T("Dlg_ExportOkMsg", path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _dialogs.ShowError(Loc.T("Dlg_ExportFail"), ex.Message);
        }
    }

    private void ImportData()
    {
        var path = _dialogs.PickImportPath();
        if (path is null) return;
        if (!_dialogs.Confirm(Loc.T("Dlg_ImportConfirmTitle"), Loc.T("Dlg_ImportConfirmMsg"))) return;

        try
        {
            var imported = _store.ImportBackup(path);
            ApplyImportedData(imported);
            Loc.SetLanguage(Data.Settings.Language);
            SaveData();
            Settings.Reload();
            Refresh();
            SettingsApplied?.Invoke();
            StatusUpdated?.Invoke(BuildTrayStatus());
            _dialogs.ShowInfo(Loc.T("Dlg_ImportOkTitle"), Loc.T("Dlg_ImportOkMsg"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or FileNotFoundException)
        {
            _dialogs.ShowError(Loc.T("Dlg_ImportFail"), ex.Message);
        }
    }

    /// <summary>Sustituye el contenido en memoria por el del respaldo (misma instancia de <see cref="Data"/>).</summary>
    private void ApplyImportedData(AppData imported)
    {
        Data.Version = imported.Version;

        var s = Data.Settings;
        var i = imported.Settings;
        s.DefaultAlertDays = i.DefaultAlertDays;
        s.DefaultAlertTime = i.DefaultAlertTime;
        s.CardAlertDays = i.CardAlertDays;
        s.CertificateAlertDays = i.CertificateAlertDays;
        s.DefaultCurrency = i.DefaultCurrency;
        s.Language = i.Language;
        s.StartWithWindows = i.StartWithWindows;
        s.CloseToTray = i.CloseToTray;
        s.StartMinimized = i.StartMinimized;
        s.CardBrands = i.CardBrands.ToList();
        s.ThemeId = string.IsNullOrWhiteSpace(i.ThemeId) ? ThemeIds.System : i.ThemeId;
        s.CustomThemes = i.CustomThemes.Select(CloneTheme).ToList();

        Data.Cards.Clear();
        Data.Cards.AddRange(imported.Cards);
        Data.Certificates.Clear();
        Data.Certificates.AddRange(imported.Certificates);
        Data.Subscriptions.Clear();
        Data.Subscriptions.AddRange(imported.Subscriptions);
        Data.AlertLog.Clear();
        Data.AlertLog.AddRange(imported.AlertLog);

        RollForwardAll();
    }

    private static ColorTheme CloneTheme(ColorTheme t) => new()
    {
        Id = t.Id,
        Name = t.Name,
        AccentHex = t.AccentHex,
        IsDark = t.IsDark,
        WindowBackgroundHex = t.WindowBackgroundHex,
        CardBackgroundHex = t.CardBackgroundHex,
        LayerBackgroundHex = t.LayerBackgroundHex,
        TextPrimaryHex = t.TextPrimaryHex,
        RenewalChipHex = t.RenewalChipHex,
        DaysBadgeHex = t.DaysBadgeHex,
        DaysBadgeTextHex = t.DaysBadgeTextHex,
        CriticalBadgeHex = t.CriticalBadgeHex,
        CriticalBadgeTextHex = t.CriticalBadgeTextHex
    };

    // --- Persistencia y refresco -------------------------------------------------------------------
    private void AfterDataChanged()
    {
        RollForwardAll();
        SaveData();
        Refresh();
        RunAlertCheck();
    }

    private void SaveData()
    {
        try
        {
            _store.Save(Data);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowError(Loc.T("Dlg_SaveFail"), ex.Message);
        }
    }

    public void Refresh()
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        _lastRefreshDay = today;

        Subscriptions.Clear();
        foreach (var s in Data.Subscriptions) Subscriptions.Add(new SubscriptionItemViewModel(s, Data, _store));

        Cards.Clear();
        foreach (var c in Data.Cards.OrderBy(c => c.ExpiryDate)) Cards.Add(new CardItemViewModel(c, Data, _store));

        Certificates.Clear();
        foreach (var c in Data.Certificates.OrderBy(c => c.ExpiryDate))
            Certificates.Add(new CertificateItemViewModel(c, Data, _store));
        RebuildCardFilters();

        AlertLog.Clear();
        foreach (var e in Data.AlertLog.Take(50)) AlertLog.Add(new AlertLogItem(e));

        BuildUpcoming(today);
        BuildAttention(today);
        BuildSummary(today);
        BuildStats(today);
        SubscriptionsView.Refresh();

        Raise(nameof(HasSubscriptions));
        Raise(nameof(NoSubscriptions));
        Raise(nameof(HasCards));
        Raise(nameof(NoCards));
        Raise(nameof(HasCertificates));
        Raise(nameof(NoCertificates));
        Raise(nameof(HasUpcoming));
        Raise(nameof(HasLog));
        Raise(nameof(HasAttention));
        Raise(nameof(NoAttention));
        Raise(nameof(MonthlyTotalText));
        Raise(nameof(MonthlyBreakdownText));
        Raise(nameof(ActiveCountText));
        Raise(nameof(NextDueText));
        Raise(nameof(NextDueDetail));
        Raise(nameof(StatsPrevMonthMonthlyTitle));
        Raise(nameof(StatsPrevMonthMonthlyText));
        Raise(nameof(StatsNextMonthMonthlyTitle));
        Raise(nameof(StatsNextMonthMonthlyText));
        Raise(nameof(StatsAveragePastText));
        Raise(nameof(StatsPrevMonthAnnualTitle));
        Raise(nameof(StatsPrevMonthAnnualText));
        Raise(nameof(StatsHasPrevMonthAnnual));
        Raise(nameof(StatsYearPastAnnualText));
        Raise(nameof(StatsHasUpcomingAnnual));
        Raise(nameof(StatsNoUpcomingAnnual));

        StatusUpdated?.Invoke(BuildTrayStatus());
    }

    private void BuildUpcoming(DateOnly today)
    {
        Upcoming.Clear();
        var items = new List<UpcomingItem>();

        foreach (var s in Data.Subscriptions)
        {
            if (!s.HasSchedule || s.Kind == SubscriptionKind.Lifetime) continue;
            var days = s.NextDueDate.DayNumber - today.DayNumber;
            if (days < 0 || days > 90) continue;
            var renew = s.IsRenewalSchedule;
            var plan = PriceSchedule.EffectivePlanName(s, today);
            var name = string.IsNullOrWhiteSpace(plan) ? s.ServiceName : $"{s.ServiceName} · {plan}";
            var period = PriceSchedule.ForDue(s, s.NextDueDate);
            var detail = !renew ? Loc.T("Up_Ends")
                : period.Skipped ? Loc.T("Up_Skip")
                : period.Amount > 0 ? Loc.T("Up_RenewsPrice", Format.Money(period.Amount, s.Currency))
                : Loc.T("Up_RenewsAuto");
            if (PriceSchedule.PromoPriceSummary(s, today) is { } promo)
                detail += " · " + promo;
            items.Add(new UpcomingItem(name, detail, Format.Date(s.NextDueDate), DaysText(days), UrgencyFor(days, 7), false, s.NextDueDate));
        }

        foreach (var c in Data.Cards)
        {
            var days = c.ExpiryDate.DayNumber - today.DayNumber;
            if (days < 0 || days > 180) continue;
            var threshold = c.AlertDaysBefore ?? Data.Settings.CardAlertDays;
            items.Add(new UpcomingItem(Loc.T("Up_CardTitle", $"{c.Brand} •••• {c.Last4}"), Loc.T("Up_CardDetail") + (string.IsNullOrWhiteSpace(c.Bank) ? "" : $" · {c.Bank}"),
                Format.Date(c.ExpiryDate), DaysText(days), UrgencyFor(days, threshold), true, c.ExpiryDate));

            if (c.EffectiveStartAlertDate is { } startAlert)
            {
                var startDays = startAlert.DayNumber - today.DayNumber;
                if (startDays >= 0 && startDays <= 180)
                {
                    var message = string.IsNullOrWhiteSpace(c.StartAlertMessage)
                        ? Loc.T("Up_CardStartDetail")
                        : c.StartAlertMessage.Trim();
                    items.Add(new UpcomingItem(
                        Loc.T("Up_CardStartTitle", $"{c.Brand} •••• {c.Last4}"),
                        message,
                        Format.Date(startAlert), DaysText(startDays), UrgencyFor(startDays, 7), true, startAlert));
                }
            }
        }

        foreach (var cert in Data.Certificates)
        {
            var days = cert.ExpiryDate.DayNumber - today.DayNumber;
            if (days < 0 || days > 180) continue;
            var threshold = cert.AlertDaysBefore ?? Data.Settings.CertificateAlertDays;
            items.Add(new UpcomingItem(
                Loc.T("Up_CertTitle", cert.Name),
                Loc.T("Up_CertDetail") + (string.IsNullOrWhiteSpace(cert.Issuer) ? "" : $" · {cert.Issuer}"),
                Format.Date(cert.ExpiryDate), DaysText(days), UrgencyFor(days, threshold), false, cert.ExpiryDate));
        }

        foreach (var i in items.OrderBy(i => i.Date)) Upcoming.Add(i);
    }

    private void BuildAttention(DateOnly today)
    {
        Attention.Clear();
        foreach (var item in AlertEngine.AttentionItems(Data, today))
        {
            var days = item.Days;
            if (item.Sub is { } sub)
            {
                var plan = PriceSchedule.EffectivePlanName(sub, today);
                var name = string.IsNullOrWhiteSpace(plan) ? sub.ServiceName : $"{sub.ServiceName} · {plan}";
                var period = PriceSchedule.ForDue(sub, sub.NextDueDate);
                var detail = sub.IsRenewalSchedule
                    ? (period.Amount > 0 ? Loc.T("Up_RenewsPrice", Format.Money(period.Amount, sub.Currency)) : Loc.T("Up_RenewsAuto"))
                    : Loc.T("Up_Ends");
                if (sub.Alert.Enabled) detail += " · " + Loc.T("Att_HasAlert");
                if (PriceSchedule.AttentionPromoDetail(sub, today) is { } promoDetail)
                    detail += " · " + promoDetail;
                Attention.Add(new AttentionItem(name, detail, Format.Date(sub.NextDueDate), DaysText(days),
                    UrgencyFor(days, AlertEngine.AttentionDays), false, sub.Id, null));
            }
            else if (item.Certificate is { } cert)
            {
                Attention.Add(new AttentionItem(
                    Loc.T("Up_CertTitle", cert.Name),
                    Loc.T("Up_CertDetail") + (string.IsNullOrWhiteSpace(cert.Issuer) ? "" : $" · {cert.Issuer}"),
                    Format.Date(cert.ExpiryDate), DaysText(days),
                    UrgencyFor(days, AlertEngine.AttentionDays), false, null, null, cert.Id));
            }
            else if (item.Card is { } card)
            {
                if (item.IsCardStart && card.EffectiveStartAlertDate is { } startAlert)
                {
                    var message = string.IsNullOrWhiteSpace(card.StartAlertMessage)
                        ? Loc.T("Up_CardStartDetail")
                        : card.StartAlertMessage.Trim();
                    Attention.Add(new AttentionItem(
                        Loc.T("Up_CardStartTitle", $"{card.Brand} •••• {card.Last4}"),
                        message,
                        Format.Date(startAlert), DaysText(days),
                        UrgencyFor(days, AlertEngine.AttentionDays), true, null, card.Id));
                }
                else
                {
                    Attention.Add(new AttentionItem(
                        Loc.T("Up_CardTitle", $"{card.Brand} •••• {card.Last4}"),
                        Loc.T("Up_CardDetail") + (string.IsNullOrWhiteSpace(card.Bank) ? "" : $" · {card.Bank}"),
                        Format.Date(card.ExpiryDate), DaysText(days),
                        UrgencyFor(days, AlertEngine.AttentionDays), true, null, card.Id));
                }
            }
        }
    }

    private static string DaysText(int days) => days switch
    {
        0 => Loc.T("Days_Today"),
        1 => Loc.T("Days_Tomorrow"),
        _ => Loc.T("Days_InDays", days)
    };

    private static Urgency UrgencyFor(int days, int threshold) =>
        days <= 0 ? Urgency.Today : days <= threshold ? Urgency.Soon : Urgency.Normal;

    private void BuildSummary(DateOnly today)
    {
        var live = Data.Subscriptions.Where(s => s.GetState(today) != SubscriptionState.Expired).ToList();
        ActiveCountText = live.Count.ToString();

        // Próximo mes calendario: cobros reales separados por periodicidad (sin promediar anuales).
        var nextStart = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
        var forecast = SpendingAnalytics.ForecastMonth(Data, nextStart.Year, nextStart.Month);
        MonthlyBreakdownText = forecast.ByCycle.Count == 0
            ? ""
            : SpendingAnalytics.FormatCycleBreakdown(forecast.ByCycle, Format.Money);
        MonthlyTotalText = forecast.Totals.Count == 0
            ? "—"
            : SpendingAnalytics.FormatTotals(forecast.Totals, Format.Money);

        var next = live.Where(s => s.HasSchedule && s.Kind != SubscriptionKind.Lifetime).OrderBy(s => s.NextDueDate).FirstOrDefault();
        if (next is null)
        {
            NextDueText = "—";
            NextDueDetail = "";
        }
        else
        {
            var days = next.NextDueDate.DayNumber - today.DayNumber;
            NextDueText = next.ServiceName;
            NextDueDetail = $"{DaysText(days)} · {Format.Date(next.NextDueDate)}";
        }
    }

    private void BuildStats(DateOnly today)
    {
        var stats = SpendingAnalytics.Build(Data, today);
        static string OrDash(IReadOnlyList<CurrencyTotal> totals) =>
            totals.Count == 0 ? "—" : SpendingAnalytics.FormatTotals(totals, Format.Money);

        var prevName = new DateOnly(stats.PreviousYear, stats.PreviousMonth, 1)
            .ToString("MMMM", Loc.Culture);
        var nextName = new DateOnly(stats.NextMonth.Year, stats.NextMonth.Month, 1)
            .ToString("MMMM yyyy", Loc.Culture);

        StatsPrevMonthMonthlyTitle = Loc.T("Stats_MonthlyPrevTitle", prevName);
        StatsPrevMonthMonthlyText = OrDash(stats.PreviousMonthMonthly);
        StatsNextMonthMonthlyTitle = Loc.T("Stats_MonthlyNextTitle", nextName);
        StatsNextMonthMonthlyText = OrDash(stats.NextMonthMonthly);
        StatsAveragePastText = OrDash(stats.AveragePastMonth);

        StatsPrevMonthAnnualTitle = Loc.T("Stats_AnnualPrevTitle", prevName);
        StatsPrevMonthAnnualText = OrDash(stats.PreviousMonthAnnual);
        StatsHasPrevMonthAnnual = stats.PreviousMonthAnnual.Count > 0;
        StatsYearPastAnnualText = OrDash(stats.YearPastAnnual);

        StatsUpcomingAnnualGroups.Clear();
        foreach (var bucket in stats.UpcomingAnnualByMonth)
        {
            var monthTitle = new DateOnly(bucket.Year, bucket.Month, 1)
                .ToString("MMMM yyyy", Loc.Culture);
            var lines = bucket.Charges
                .Select(c => new StatsLineItem(
                    Format.Date(c.Date),
                    c.ServiceName,
                    c.CycleLabel,
                    Format.Money(c.Amount, c.Currency)))
                .ToList();
            StatsUpcomingAnnualGroups.Add(new StatsMonthGroupItem(
                monthTitle,
                OrDash(bucket.Totals),
                lines));
        }
        StatsHasUpcomingAnnual = StatsUpcomingAnnualGroups.Count > 0;
        StatsNoUpcomingAnnual = !StatsHasUpcomingAnnual;
    }

    private void OpenLink(SubscriptionLink? link)
    {
        if (link is null || string.IsNullOrWhiteSpace(link.Url)) return;
        var url = link.Url.Trim();
        if (!url.Contains("://", StringComparison.Ordinal)) url = "https://" + url;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception)
        {
            _dialogs.ShowError(Loc.T("Dlg_OpenLinkFail"), ex.Message);
        }
    }

    private string BuildTrayStatus()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var live = Data.Subscriptions.Where(s => s.GetState(today) != SubscriptionState.Expired).ToList();
        if (live.Count == 0) return Loc.T("Tray_NoActive");
        var next = live.Where(s => s.HasSchedule && s.Kind != SubscriptionKind.Lifetime).OrderBy(s => s.NextDueDate).FirstOrDefault();
        if (next is null) return Loc.T("Tray_StatusSimple", live.Count);
        var days = next.NextDueDate.DayNumber - today.DayNumber;
        return Loc.T("Tray_Status", live.Count, next.ServiceName, Format.LowerFirst(DaysText(days)));
    }

    private bool FilterSubscription(object obj)
    {
        if (obj is not SubscriptionItemViewModel item) return false;

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var q = SearchText.Trim();
            var haystack = $"{item.ServiceName} {item.Model.PlanName} {item.Model.SubscribedVia} {item.CardText}";
            if (haystack.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) < 0) return false;
        }

        var matchesKind = Filter.Value switch
        {
            SubscriptionFilter.Automatic => item.IsAutomatic && !item.IsExpired,
            SubscriptionFilter.Stopped => !item.IsAutomatic && !item.IsExpired,
            SubscriptionFilter.Soon => !item.IsExpired && item.Urgency is Urgency.Soon or Urgency.Today,
            SubscriptionFilter.Expired => item.IsExpired,
            _ => true
        };
        if (!matchesKind) return false;

        return CardFilter.Kind switch
        {
            CardFilterKind.None => item.CardId is null,
            CardFilterKind.Card => item.CardId == CardFilter.CardId,
            _ => true
        };
    }

    private void RebuildCardFilters()
    {
        var selectedKind = _cardFilter.Kind;
        var selectedId = _cardFilter.CardId;

        CardFilterOptions.Clear();
        var all = new CardFilterOption(CardFilterKind.All) { Label = Loc.T("Filter_CardAll") };
        var none = new CardFilterOption(CardFilterKind.None) { Label = Loc.T("Filter_CardNone") };
        CardFilterOptions.Add(all);
        CardFilterOptions.Add(none);

        CardFilterOption? match = selectedKind == CardFilterKind.None ? none : all;
        foreach (var card in Data.Cards.OrderBy(c => c.Brand).ThenBy(c => c.Last4))
        {
            var option = new CardFilterOption(CardFilterKind.Card, card.Id)
            {
                Label = card.DisplayName
            };
            CardFilterOptions.Add(option);
            if (selectedKind == CardFilterKind.Card && selectedId == card.Id)
                match = option;
        }

        _cardFilter = match;
        Raise(nameof(CardFilter));
    }
}

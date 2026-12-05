using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Suscripciones.App.Services;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.App.ViewModels;

public sealed class BenefitEditorItem : ObservableObject
{
    private BenefitKind _kind = BenefitKind.Tokens;
    private string _amountText = "";
    private string _unit = "";
    private string _note = "";

    public BenefitKind Kind
    {
        get => _kind;
        set
        {
            if (Set(ref _kind, value))
            {
                Raise(nameof(UnitHint));
                Raise(nameof(UnitEnabled));
            }
        }
    }
    public string AmountText { get => _amountText; set => Set(ref _amountText, value); }
    public string Unit { get => _unit; set => Set(ref _unit, value); }
    public string Note { get => _note; set => Set(ref _note, value); }

    public string UnitHint => Kind switch
    {
        BenefitKind.Money => Loc.T("Benefit_HintMoney"),
        BenefitKind.Other => Loc.T("Benefit_HintOther"),
        _ => "—"
    };
    public bool UnitEnabled => Kind is BenefitKind.Money or BenefitKind.Other;
}

public sealed class LinkEditorItem : ObservableObject
{
    private string _label = "";
    private string _url = "";
    public string Label { get => _label; set => Set(ref _label, value); }
    public string Url { get => _url; set => Set(ref _url, value); }
}

public sealed class PromoEditorItem : ObservableObject
{
    private PriceRuleKind _kind = PriceRuleKind.DiscountPercent;
    private string _percentText = "50";
    private string _durationText = "1";
    private Option<IntervalUnit> _durationUnit;
    private Option<PriceAmountBasis> _priceBasis;
    private Option<FreeTimePhase> _freePhase;
    private string _upgradePlan = "Pro";
    private string _afterPlan = "Basic";
    private DateTime? _payFromDate;
    private bool _usePayFromDate;

    public PromoEditorItem(
        Option<IntervalUnit> durationUnit,
        Option<PriceAmountBasis> priceBasis,
        Option<FreeTimePhase> freePhase)
    {
        _durationUnit = durationUnit;
        _priceBasis = priceBasis;
        _freePhase = freePhase;
    }

    /// <summary>Inicio ya guardado; las nuevas usan la fecha de contratación o hoy.</summary>
    public DateOnly? ExistingStartDate { get; init; }

    public PriceRuleKind Kind
    {
        get => _kind;
        set
        {
            if (Set(ref _kind, value))
            {
                Raise(nameof(ShowPercent));
                Raise(nameof(ShowFree));
                Raise(nameof(ShowUpgrade));
                Raise(nameof(ShowDuration));
            }
        }
    }

    public string PercentText { get => _percentText; set => Set(ref _percentText, value); }
    public string DurationText { get => _durationText; set => Set(ref _durationText, value); }
    public Option<IntervalUnit> DurationUnit { get => _durationUnit; set => Set(ref _durationUnit, value); }
    public Option<PriceAmountBasis> PriceBasis { get => _priceBasis; set => Set(ref _priceBasis, value); }
    public Option<FreeTimePhase> FreePhase { get => _freePhase; set => Set(ref _freePhase, value); }
    public string UpgradePlan { get => _upgradePlan; set => Set(ref _upgradePlan, value); }
    public string AfterPlan { get => _afterPlan; set => Set(ref _afterPlan, value); }
    public DateTime? PayFromDate { get => _payFromDate; set => Set(ref _payFromDate, value); }
    public bool UsePayFromDate
    {
        get => _usePayFromDate;
        set
        {
            if (Set(ref _usePayFromDate, value))
                Raise(nameof(ShowDuration));
        }
    }

    public bool ShowPercent => Kind == PriceRuleKind.DiscountPercent;
    public bool ShowFree => Kind == PriceRuleKind.FreeTime;
    public bool ShowUpgrade => Kind == PriceRuleKind.PlanUpgrade;
    public bool ShowDuration => Kind != PriceRuleKind.FreeTime || !UsePayFromDate;
}

public sealed class SubscriptionEditorViewModel : ObservableObject
{
    private static readonly string[] CurrencyList = { "USD", "EUR", "MXN", "COP", "PEN", "ARS", "CLP", "BRL", "GBP" };
    private static string[] PlanList => new[]
    {
        Loc.T("Plan_Free"), Loc.T("Plan_Basic"), Loc.T("Plan_Standard"), "Plus", "Pro", "Premium",
        Loc.T("Plan_Family"), Loc.T("Plan_Team"), Loc.T("Plan_Business")
    };

    private readonly Subscription _original;
    private readonly bool _isNew;
    private readonly AppData _data;
    private readonly DataStore _store;
    private readonly IDialogService _dialogs;
    private readonly string? _originalImage;

    private string _serviceName;
    private string _subscribedVia;
    private string _accountLogin;
    private Option<SubscriptionKind> _kind;
    private bool _alertOnPaymentChange;
    private string _planName;
    private string _planFeatures;
    private string _notes;
    private string _priceText;
    private string _currency;
    private Option<BillingCycle> _cycle;
    private string _customEveryText;
    private Option<IntervalUnit> _customUnit;
    private DateTime? _startDate;
    private DateTime? _dueDate;
    private bool _useManualDue;
    private bool _computingDue;
    private bool _isAutomatic;
    private Option<Guid?> _card;
    private string? _imageFile;
    private BitmapSource? _imagePreview;
    private bool _alertsEnabled;
    private AlertMode _alertMode;
    private string _daysText;
    private DateTime? _specificDate;
    private string _timeText;
    private string _error = "";

    public SubscriptionEditorViewModel(Subscription? existing, AppData data, DataStore store, IDialogService dialogs)
    {
        _isNew = existing is null;
        _original = existing is null ? NewDefault(data.Settings) : DataStore.Clone(existing);
        _data = data;
        _store = store;
        _dialogs = dialogs;
        _originalImage = _original.ImageFile;

        var s = _original;
        _serviceName = s.ServiceName;
        _subscribedVia = s.SubscribedVia;
        _accountLogin = s.AccountLogin;
        _planName = s.PlanName;
        _planFeatures = s.PlanFeatures;
        _notes = s.Notes;
        _priceText = s.Price > 0 ? s.Price.ToString("0.##", Loc.Culture) : "";
        _currency = s.Currency;
        CycleOptions = new[]
        {
            new Option<BillingCycle>(BillingCycle.Weekly, Loc.T("Opt_Weekly")),
            new Option<BillingCycle>(BillingCycle.Biweekly, Loc.T("Opt_Biweekly")),
            new Option<BillingCycle>(BillingCycle.Monthly, Loc.T("Opt_Monthly")),
            new Option<BillingCycle>(BillingCycle.Bimonthly, Loc.T("Opt_Bimonthly")),
            new Option<BillingCycle>(BillingCycle.Quarterly, Loc.T("Opt_Quarterly")),
            new Option<BillingCycle>(BillingCycle.Semiannual, Loc.T("Opt_Semiannual")),
            new Option<BillingCycle>(BillingCycle.Annual, Loc.T("Opt_Annual")),
            new Option<BillingCycle>(BillingCycle.Custom, Loc.T("Opt_Custom"))
        };
        UnitOptions = new[]
        {
            new Option<IntervalUnit>(IntervalUnit.Day, Loc.T("Unit_Days")),
            new Option<IntervalUnit>(IntervalUnit.Week, Loc.T("Unit_Weeks")),
            new Option<IntervalUnit>(IntervalUnit.Month, Loc.T("Unit_Months")),
            new Option<IntervalUnit>(IntervalUnit.Year, Loc.T("Unit_Years"))
        };
        KindOptions = new[]
        {
            new Option<SubscriptionKind>(SubscriptionKind.Paid, Loc.T("Kind_Paid")),
            new Option<SubscriptionKind>(SubscriptionKind.Free, Loc.T("Kind_Free")),
            new Option<SubscriptionKind>(SubscriptionKind.Lifetime, Loc.T("Kind_Lifetime")),
            new Option<SubscriptionKind>(SubscriptionKind.Undefined, Loc.T("Kind_Undefined"))
        };
        _kind = KindOptions.First(o => o.Value == s.Kind);
        PromoKindOptions = new[]
        {
            new Option<PriceRuleKind>(PriceRuleKind.DiscountPercent, Loc.T("Promo_KindDiscount")),
            new Option<PriceRuleKind>(PriceRuleKind.FreeTime, Loc.T("Promo_KindFreeTime")),
            new Option<PriceRuleKind>(PriceRuleKind.PlanUpgrade, Loc.T("Promo_KindUpgrade"))
        };
        PriceBasisOptions = new[]
        {
            new Option<PriceAmountBasis>(PriceAmountBasis.Regular, Loc.T("Promo_BasisRegular")),
            new Option<PriceAmountBasis>(PriceAmountBasis.Current, Loc.T("Promo_BasisCurrent"))
        };
        FreePhaseOptions = new[]
        {
            new Option<FreeTimePhase>(FreeTimePhase.FromStart, Loc.T("Promo_FreeFromStart")),
            new Option<FreeTimePhase>(FreeTimePhase.AfterFirstPayment, Loc.T("Promo_FreeAfterFirstPay"))
        };
        foreach (var link in s.Links)
            Links.Add(new LinkEditorItem { Label = link.Label, Url = link.Url });
        foreach (var rule in s.PriceRules)
        {
            if (rule.Kind is PriceRuleKind.SkipPeriod or PriceRuleKind.FreePeriods) continue;
            var unit = UnitOptions.FirstOrDefault(u => u.Value == rule.DurationUnit) ?? UnitOptions[2];
            var basis = PriceBasisOptions.FirstOrDefault(o => o.Value == rule.PriceBasis) ?? PriceBasisOptions[0];
            var phase = FreePhaseOptions.FirstOrDefault(o => o.Value == rule.FreePhase) ?? FreePhaseOptions[0];
            Promos.Add(new PromoEditorItem(unit, basis, phase)
            {
                Kind = rule.Kind is PriceRuleKind.DiscountPercent or PriceRuleKind.FreeTime or PriceRuleKind.PlanUpgrade
                    ? rule.Kind
                    : PriceRuleKind.DiscountPercent,
                PercentText = rule.PercentOff > 0
                    ? rule.PercentOff.ToString("0.##", CultureInfo.InvariantCulture)
                    : "50",
                DurationText = Math.Max(1, rule.DurationValue).ToString(CultureInfo.InvariantCulture),
                UpgradePlan = string.IsNullOrWhiteSpace(rule.UpgradePlanName) ? "Pro" : rule.UpgradePlanName,
                AfterPlan = string.IsNullOrWhiteSpace(rule.AfterPlanName)
                    ? (string.IsNullOrWhiteSpace(s.PlanName) ? "Basic" : s.PlanName)
                    : rule.AfterPlanName,
                UsePayFromDate = rule.PayFromDate is not null,
                PayFromDate = rule.PayFromDate?.ToDateTime(TimeOnly.MinValue),
                ExistingStartDate = rule.StartDate
            });
        }
        _alertOnPaymentChange = s.Alert.AlertOnPaymentChange;
        _cycle = CycleOptions.First(o => o.Value == s.Cycle);
        _customEveryText = Math.Max(1, s.CustomEvery).ToString(CultureInfo.InvariantCulture);
        _customUnit = UnitOptions.First(o => o.Value == s.CustomUnit);
        _startDate = s.StartDate?.ToDateTime(TimeOnly.MinValue);
        _dueDate = s.NextDueDate.ToDateTime(TimeOnly.MinValue);
        _isAutomatic = s.Renewal == RenewalMode.Automatic;

        CardOptions = new[] { new Option<Guid?>(null, Loc.T("Opt_NoCard")) }
            .Concat(data.Cards.Select(c => new Option<Guid?>(c.Id, c.DisplayName)))
            .ToList();
        _card = CardOptions.FirstOrDefault(o => o.Value == s.CardId) ?? CardOptions[0];

        _imageFile = s.ImageFile;
        _imagePreview = ImageLoader.Load(store.GetImagePath(_imageFile), 200);

        BenefitKindOptions = new[]
        {
            new Option<BenefitKind>(BenefitKind.Tokens, Loc.T("Benefit_Tokens")),
            new Option<BenefitKind>(BenefitKind.Credits, Loc.T("Benefit_Credits")),
            new Option<BenefitKind>(BenefitKind.Money, Loc.T("Benefit_Money")),
            new Option<BenefitKind>(BenefitKind.Other, Loc.T("Benefit_Other"))
        };
        foreach (var b in s.Benefits)
        {
            Benefits.Add(new BenefitEditorItem
            {
                Kind = b.Kind,
                AmountText = b.Amount.ToString("0.##", Loc.Culture),
                Unit = b.Unit,
                Note = b.Note
            });
        }

        _alertsEnabled = s.Alert.Enabled;
        _alertMode = s.Alert.Mode;
        _daysText = string.Join(", ", s.Alert.DaysBefore.Count > 0 ? s.Alert.DaysBefore : new List<int> { data.Settings.DefaultAlertDays });
        _specificDate = s.Alert.SpecificDate?.ToDateTime(TimeOnly.MinValue);
        _timeText = s.Alert.TimeOfDay?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "";

        Currencies = CurrencyList.Contains(_currency) ? CurrencyList : CurrencyList.Append(_currency).ToArray();
        Plans = PlanList.Contains(_planName) || string.IsNullOrWhiteSpace(_planName) ? PlanList : PlanList.Append(_planName).ToArray();

        PickImageCommand = new RelayCommand(PickImage);
        AdjustImageCommand = new RelayCommand(AdjustImage, () => _imageFile is not null);
        RemoveImageCommand = new RelayCommand(RemoveImage, () => _imageFile is not null);
        AddBenefitCommand = new RelayCommand(() => Benefits.Add(new BenefitEditorItem
        {
            Kind = BenefitKind.Tokens,
            Unit = ""
        }));
        RemoveBenefitCommand = new RelayCommand(p =>
        {
            if (p is BenefitEditorItem b) Benefits.Remove(b);
        });
        AddLinkCommand = new RelayCommand(() => Links.Add(new LinkEditorItem()));
        RemoveLinkCommand = new RelayCommand(p => { if (p is LinkEditorItem l) Links.Remove(l); });
        AddPromoCommand = new RelayCommand(() =>
            Promos.Add(new PromoEditorItem(UnitOptions[2], PriceBasisOptions[0], FreePhaseOptions[0])
            {
                AfterPlan = string.IsNullOrWhiteSpace(PlanName) ? "Basic" : PlanName.Trim()
            }));
        RemovePromoCommand = new RelayCommand(p => { if (p is PromoEditorItem r) Promos.Remove(r); });
        SaveCommand = new RelayCommand(Save);
        CancelCommand = new RelayCommand(Cancel);

        RecomputeDue();
    }

    private static Subscription NewDefault(AppSettings settings)
    {
        var due = DateOnly.FromDateTime(DateTime.Today).AddMonths(1);
        return new Subscription
        {
            Currency = settings.DefaultCurrency,
            StartDate = DateOnly.FromDateTime(DateTime.Today),
            NextDueDate = due,
            AnchorDate = due
        };
    }

    // --- Resultado ---------------------------------------------------------------------------------
    public Subscription? Result { get; private set; }
    public event Action<bool>? CloseRequested;

    public string WindowTitle => Loc.T(_isNew ? "Ed_NewSub" : "Ed_EditSub");

    // --- Listas ------------------------------------------------------------------------------------
    public IReadOnlyList<Option<BillingCycle>> CycleOptions { get; }
    public IReadOnlyList<Option<IntervalUnit>> UnitOptions { get; }
    public IReadOnlyList<Option<Guid?>> CardOptions { get; }
    public IReadOnlyList<Option<BenefitKind>> BenefitKindOptions { get; }
    public IReadOnlyList<Option<SubscriptionKind>> KindOptions { get; }
    public IReadOnlyList<Option<PriceRuleKind>> PromoKindOptions { get; }
    public IReadOnlyList<Option<PriceAmountBasis>> PriceBasisOptions { get; }
    public IReadOnlyList<Option<FreeTimePhase>> FreePhaseOptions { get; }
    public IReadOnlyList<string> Currencies { get; }
    public IReadOnlyList<string> Plans { get; }
    public ObservableCollection<BenefitEditorItem> Benefits { get; } = new();
    public ObservableCollection<LinkEditorItem> Links { get; } = new();
    public ObservableCollection<PromoEditorItem> Promos { get; } = new();

    // --- Datos generales ---------------------------------------------------------------------------
    public string ServiceName { get => _serviceName; set { if (Set(ref _serviceName, value)) Raise(nameof(Initial)); } }
    public string SubscribedVia { get => _subscribedVia; set => Set(ref _subscribedVia, value); }
    public string AccountLogin { get => _accountLogin; set => Set(ref _accountLogin, value); }
    public Option<SubscriptionKind> Kind
    {
        get => _kind;
        set
        {
            if (!Set(ref _kind, value)) return;
            Raise(nameof(ShowsSchedule));
            Raise(nameof(ShowsPriceRules));
            if (!ShowsSchedule) UseManualDue = false;
            else RecomputeDue();
        }
    }
    public bool ShowsSchedule => Kind.Value is SubscriptionKind.Paid or SubscriptionKind.Free or SubscriptionKind.Undefined;
    public bool ShowsPriceRules => Kind.Value is SubscriptionKind.Paid or SubscriptionKind.Free;
    public string PlanName { get => _planName; set => Set(ref _planName, value); }
    public string PlanFeatures { get => _planFeatures; set => Set(ref _planFeatures, value); }
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    // --- Cobro -------------------------------------------------------------------------------------
    public string PriceText { get => _priceText; set => Set(ref _priceText, value); }
    public string Currency { get => _currency; set => Set(ref _currency, value); }

    public Option<BillingCycle> Cycle
    {
        get => _cycle;
        set
        {
            if (!Set(ref _cycle, value)) return;
            Raise(nameof(IsCustomCycle));
            RecomputeDue();
        }
    }
    public bool IsCustomCycle => _cycle.Value == BillingCycle.Custom;
    public string CustomEveryText
    {
        get => _customEveryText;
        set { if (Set(ref _customEveryText, value)) RecomputeDue(); }
    }
    public Option<IntervalUnit> CustomUnit
    {
        get => _customUnit;
        set { if (Set(ref _customUnit, value)) RecomputeDue(); }
    }

    public DateTime? StartDate
    {
        get => _startDate;
        set { if (Set(ref _startDate, value)) RecomputeDue(); }
    }

    /// <summary>
    /// Fecha de vencimiento. Mientras <see cref="UseManualDue"/> sea false se calcula sola (contratación + periodicidad)
    /// y el campo está deshabilitado; asignarla a mano activa la opción manual.
    /// </summary>
    public DateTime? DueDate
    {
        get => _dueDate;
        set
        {
            if (!Set(ref _dueDate, value)) return;
            if (!_useManualDue && !_computingDue) UseManualDue = true;
        }
    }

    /// <summary>El usuario indica el vencimiento a mano (opcional; por defecto desactivado).</summary>
    public bool UseManualDue
    {
        get => _useManualDue;
        set
        {
            if (!Set(ref _useManualDue, value)) return;
            if (!value) RecomputeDue();
        }
    }

    private void RecomputeDue()
    {
        if (!ShowsSchedule || _useManualDue || !TryComputeAutoDue(out var due, out _)) return;
        _computingDue = true;
        try { DueDate = due.ToDateTime(TimeOnly.MinValue); }
        finally { _computingDue = false; }
    }

    /// <summary>
    /// Vencimiento automático y su fecha ancla. En una suscripción nueva: primer cobro un periodo después de la
    /// contratación (o el siguiente si ya pasó). En una existente sin cambios de fecha de contratación ni
    /// periodicidad se conserva el actual.
    /// </summary>
    private bool TryComputeAutoDue(out DateOnly due, out DateOnly anchor)
    {
        due = anchor = default;
        var today = DateOnly.FromDateTime(DateTime.Today);

        var every = 1;
        if (IsCustomCycle && (!int.TryParse(CustomEveryText, NumberStyles.Integer, CultureInfo.InvariantCulture, out every) || every < 1 || every > 999))
            return false;
        var interval = BillingCalendar.GetInterval(Cycle.Value, every, CustomUnit.Value);
        DateOnly? start = StartDate is { } sd ? DateOnly.FromDateTime(sd) : null;

        if (!_isNew && start == _original.StartDate && interval == BillingCalendar.GetInterval(_original))
        {
            due = _original.NextDueDate;
            anchor = _original.AnchorDate;
            return true;
        }

        var startChanged = _isNew || (start is not null && start != _original.StartDate);
        anchor = startChanged ? start ?? today : _original.AnchorDate;
        var reference = startChanged ? Max(today, BillingCalendar.AddPeriods(anchor, interval, 1)) : today;
        due = BillingCalendar.NextOnOrAfter(anchor, interval, reference);
        return true;
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a >= b ? a : b;

    // Solo reaccionamos a IsChecked=true: el GroupName de WPF pone false al desmarcar y no debe cambiar el modo.
    public bool IsAutomatic
    {
        get => _isAutomatic;
        set { if (value) SetRenewal(true); }
    }
    public bool IsStopped
    {
        get => !_isAutomatic;
        set { if (value) SetRenewal(false); }
    }

    private void SetRenewal(bool automatic)
    {
        if (_isAutomatic == automatic) return;
        _isAutomatic = automatic;
        Raise(nameof(IsAutomatic));
        Raise(nameof(IsStopped));
    }

    public Option<Guid?> Card { get => _card; set => Set(ref _card, value); }

    // --- Imagen ------------------------------------------------------------------------------------
    public BitmapSource? ImagePreview { get => _imagePreview; private set { if (Set(ref _imagePreview, value)) Raise(nameof(HasImage)); } }
    public bool HasImage => _imagePreview is not null;
    public string Initial => string.IsNullOrWhiteSpace(_serviceName) ? "?" : _serviceName.Trim()[..1].ToUpperInvariant();

    // --- Alertas -----------------------------------------------------------------------------------
    public bool AlertsEnabled { get => _alertsEnabled; set => Set(ref _alertsEnabled, value); }
    public bool AlertOnPaymentChange { get => _alertOnPaymentChange; set => Set(ref _alertOnPaymentChange, value); }

    public bool IsModeDefault { get => _alertMode == AlertMode.Default; set { if (value) SetMode(AlertMode.Default); } }
    public bool IsModeDays { get => _alertMode == AlertMode.DaysBefore; set { if (value) SetMode(AlertMode.DaysBefore); } }
    public bool IsModeDate { get => _alertMode == AlertMode.SpecificDate; set { if (value) SetMode(AlertMode.SpecificDate); } }

    private void SetMode(AlertMode mode)
    {
        if (_alertMode == mode) return;
        _alertMode = mode;
        Raise(nameof(IsModeDefault));
        Raise(nameof(IsModeDays));
        Raise(nameof(IsModeDate));
    }

    public string DaysText { get => _daysText; set => Set(ref _daysText, value); }
    public DateTime? SpecificDate { get => _specificDate; set => Set(ref _specificDate, value); }
    public string TimeText { get => _timeText; set => Set(ref _timeText, value); }

    public string DefaultAlertDescription =>
        Loc.T("Ed_DefaultAlertDesc", _data.Settings.DefaultAlertDays, _data.Settings.DefaultAlertTime.ToString("HH:mm", CultureInfo.InvariantCulture));
    public string TimeHint => Loc.T("Ed_TimeHint", _data.Settings.DefaultAlertTime.ToString("HH:mm", CultureInfo.InvariantCulture));

    public string Error { get => _error; private set { if (Set(ref _error, value)) Raise(nameof(HasError)); } }
    public bool HasError => !string.IsNullOrEmpty(_error);

    // --- Comandos ----------------------------------------------------------------------------------
    public ICommand PickImageCommand { get; }
    public ICommand AdjustImageCommand { get; }
    public ICommand RemoveImageCommand { get; }
    public ICommand AddBenefitCommand { get; }
    public ICommand RemoveBenefitCommand { get; }
    public ICommand AddLinkCommand { get; }
    public ICommand RemoveLinkCommand { get; }
    public ICommand AddPromoCommand { get; }
    public ICommand RemovePromoCommand { get; }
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

    /// <summary>Borra la imagen importada en esta sesión de edición (si no es la original).</summary>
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
        if (!TryBuild(out var result, out var error))
        {
            Error = error;
            return;
        }

        // Si se reemplazó o quitó la imagen original, se elimina el archivo anterior.
        if (_originalImage is not null && _originalImage != _imageFile)
            _store.DeleteImage(_originalImage);

        Result = result;
        CloseRequested?.Invoke(true);
    }

    private bool TryBuild(out Subscription result, out string error)
    {
        result = _original;
        error = "";

        var service = ServiceName.Trim();
        if (service.Length == 0) { error = Loc.T("Err_ServiceRequired"); return false; }

        decimal price = 0;
        if (!string.IsNullOrWhiteSpace(PriceText) && !TryParseDecimal(PriceText, out price))
        { error = Loc.T("Err_PriceInvalid"); return false; }
        if (price < 0) { error = Loc.T("Err_PriceNegative"); return false; }

        var customEvery = 1;
        if (IsCustomCycle && (!int.TryParse(CustomEveryText, NumberStyles.Integer, CultureInfo.InvariantCulture, out customEvery) || customEvery < 1 || customEvery > 999))
        { error = Loc.T("Err_CustomEvery"); return false; }

        var benefits = new List<PlanBenefit>();
        foreach (var b in Benefits)
        {
            if (string.IsNullOrWhiteSpace(b.AmountText) && string.IsNullOrWhiteSpace(b.Unit) && string.IsNullOrWhiteSpace(b.Note)) continue;
            if (!TryParseDecimal(b.AmountText, out var amount) || amount < 0)
            { error = Loc.T("Err_BenefitAmount"); return false; }
            if (b.Kind == BenefitKind.Money && string.IsNullOrWhiteSpace(b.Unit))
            { error = Loc.T("Err_BenefitCurrency"); return false; }
            benefits.Add(new PlanBenefit { Kind = b.Kind, Amount = amount, Unit = b.Unit.Trim(), Note = b.Note.Trim() });
        }

        DateOnly due = DateOnly.FromDateTime(DateTime.Today);
        DateOnly anchor = due;
        if (ShowsSchedule)
        {
            if (UseManualDue)
            {
                if (DueDate is null) { error = Loc.T("Err_DueRequired"); return false; }
                due = DateOnly.FromDateTime(DueDate.Value);
                anchor = !_isNew && due == _original.NextDueDate ? _original.AnchorDate : due;
            }
            else if (!TryComputeAutoDue(out due, out anchor))
            {
                error = Loc.T("Err_CustomEvery");
                return false;
            }
        }

        var links = new List<SubscriptionLink>();
        foreach (var l in Links)
        {
            var url = l.Url.Trim();
            if (url.Length == 0 && l.Label.Trim().Length == 0) continue;
            if (url.Length == 0) { error = Loc.T("Err_LinkUrl"); return false; }
            links.Add(new SubscriptionLink { Label = string.IsNullOrWhiteSpace(l.Label) ? url : l.Label.Trim(), Url = url });
        }

        var rules = new List<PriceRule>();
        if (ShowsPriceRules)
        {
            var defaultStart = StartDate is { } sd
                ? DateOnly.FromDateTime(sd)
                : DateOnly.FromDateTime(DateTime.Today);
            foreach (var p in Promos)
            {
                var duration = 1;
                if (p.ShowDuration)
                {
                    if (!int.TryParse(p.DurationText, NumberStyles.Integer, CultureInfo.InvariantCulture, out duration) || duration < 1 || duration > 999)
                    { error = Loc.T("Err_PromoDuration"); return false; }
                }
                decimal pct = 0;
                if (p.ShowPercent && (!TryParseDecimal(p.PercentText, out pct) || pct <= 0 || pct > 100))
                { error = Loc.T("Err_PromoPercent"); return false; }
                var upgrade = p.UpgradePlan.Trim();
                var after = p.AfterPlan.Trim();
                if (p.ShowUpgrade)
                {
                    if (upgrade.Length == 0) { error = Loc.T("Err_PromoUpgrade"); return false; }
                    if (after.Length == 0) { error = Loc.T("Err_PromoAfterPlan"); return false; }
                }
                DateOnly? payFrom = null;
                if (p.ShowFree && p.UsePayFromDate)
                {
                    if (p.PayFromDate is null) { error = Loc.T("Err_PromoPayFrom"); return false; }
                    payFrom = DateOnly.FromDateTime(p.PayFromDate.Value);
                    var start = p.ExistingStartDate ?? defaultStart;
                    if (payFrom <= start) { error = Loc.T("Err_PromoPayFrom"); return false; }
                }
                rules.Add(new PriceRule
                {
                    Kind = p.Kind,
                    StartDate = p.ExistingStartDate ?? defaultStart,
                    DurationValue = duration,
                    DurationUnit = p.DurationUnit.Value,
                    PercentOff = pct,
                    PriceBasis = p.PriceBasis.Value,
                    FreePhase = p.FreePhase.Value,
                    PayFromDate = payFrom,
                    UpgradePlanName = upgrade,
                    AfterPlanName = after
                });
            }

        }

        var alert = new AlertSettings { Enabled = AlertsEnabled && ShowsSchedule, Mode = _alertMode, AlertOnPaymentChange = AlertOnPaymentChange };
        if (AlertsEnabled)
        {
            if (_alertMode == AlertMode.DaysBefore)
            {
                if (!TryParseDays(DaysText, out var days))
                { error = Loc.T("Err_Days"); return false; }
                alert.DaysBefore = days;
            }
            else if (_alertMode == AlertMode.SpecificDate)
            {
                if (SpecificDate is null) { error = Loc.T("Err_AlertDateRequired"); return false; }
                var specific = DateOnly.FromDateTime(SpecificDate.Value);
                if (specific > due) { error = Loc.T("Err_AlertDateAfter"); return false; }
                alert.SpecificDate = specific;
            }

            if (!string.IsNullOrWhiteSpace(TimeText))
            {
                if (!TimeOnly.TryParseExact(TimeText.Trim(), new[] { "H:mm", "HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                { error = Loc.T("Err_Time"); return false; }
                alert.TimeOfDay = time;
            }
        }
        else
        {
            alert.DaysBefore = _original.Alert.DaysBefore;
        }
        if (alert.DaysBefore.Count == 0) alert.DaysBefore = new List<int> { _data.Settings.DefaultAlertDays };

        var s = _original;
        var oldInterval = BillingCalendar.GetInterval(s);
        var newCycle = Cycle.Value;
        var newUnit = CustomUnit.Value;
        var newInterval = BillingCalendar.GetInterval(newCycle, customEvery, newUnit);
        var scheduleChanged = _isNew || due != s.NextDueDate || anchor != s.AnchorDate || oldInterval != newInterval;
        var alertChanged = scheduleChanged || !SameAlert(s.Alert, alert);

        s.ServiceName = service;
        s.SubscribedVia = SubscribedVia.Trim();
        s.AccountLogin = AccountLogin.Trim();
        s.Kind = Kind.Value;
        s.HasSchedule = ShowsSchedule;
        var planName = PlanName.Trim();
        var upgradeRule = rules.FirstOrDefault(r => r.Kind == PriceRuleKind.PlanUpgrade);
        if (upgradeRule is not null && !string.IsNullOrWhiteSpace(upgradeRule.AfterPlanName))
            planName = upgradeRule.AfterPlanName.Trim();
        s.PlanName = planName;
        s.PlanFeatures = PlanFeatures.Trim();
        s.Notes = Notes.Trim();
        s.Price = price;
        s.Currency = string.IsNullOrWhiteSpace(Currency) ? _data.Settings.DefaultCurrency : Currency.Trim().ToUpperInvariant();
        s.Cycle = newCycle;
        s.CustomEvery = customEvery;
        s.CustomUnit = newUnit;
        s.StartDate = StartDate is null ? null : DateOnly.FromDateTime(StartDate.Value);
        s.Renewal = !ShowsSchedule ? RenewalMode.Automatic : (IsAutomatic ? RenewalMode.Automatic : RenewalMode.Stopped);
        s.CardId = Card.Value;
        s.ImageFile = _imageFile;
        s.Benefits = benefits;
        s.Links = links;
        s.PriceRules = rules;
        s.Alert = alert;

        if (ShowsSchedule && scheduleChanged)
        {
            s.NextDueDate = due;
            s.AnchorDate = anchor;
        }
        if (alertChanged) s.FiredAlerts.Clear();
        if (AlertOnPaymentChange && (s.RecordedPaymentAmount is null || s.RecordedPaymentDate is null))
            AlertEngine.RecordCurrentPayment(s);

        result = s;
        return true;
    }

    private static bool SameAlert(AlertSettings a, AlertSettings b) =>
        a.Enabled == b.Enabled && a.Mode == b.Mode && a.SpecificDate == b.SpecificDate &&
        a.TimeOfDay == b.TimeOfDay && a.AlertOnPaymentChange == b.AlertOnPaymentChange &&
        a.DaysBefore.OrderBy(x => x).SequenceEqual(b.DaysBefore.OrderBy(x => x));

    public static bool TryParseDecimal(string text, out decimal value)
    {
        text = text.Trim();
        return decimal.TryParse(text, NumberStyles.Number, Loc.Culture, out value)
               || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryParseDays(string text, out List<int> days)
    {
        days = new List<int>();
        foreach (var part in text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var d) || d < 0 || d > 365)
                return false;
            days.Add(d);
        }
        days = days.Distinct().OrderByDescending(d => d).ToList();
        return days.Count > 0;
    }
}

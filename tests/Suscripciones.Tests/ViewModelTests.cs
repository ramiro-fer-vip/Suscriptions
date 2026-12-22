using Suscripciones.App.Services;
using Suscripciones.App.ViewModels;
using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.Tests;

internal sealed class FakeDialogs : IDialogService
{
    public Func<Subscription?, Subscription?> OnEditSubscription { get; set; } = _ => null;
    public Func<PaymentCard?, PaymentCard?> OnEditCard { get; set; } = _ => null;
    public Func<Certificate?, Certificate?> OnEditCertificate { get; set; } = _ => null;
    public bool ConfirmResult { get; set; } = true;
    public string? ImageToPick { get; set; }
    public List<string> Errors { get; } = new();

    public Subscription? EditSubscription(Subscription? existing) => OnEditSubscription(existing);
    public PaymentCard? EditCard(PaymentCard? existing) => OnEditCard(existing);
    public Certificate? EditCertificate(Certificate? existing) => OnEditCertificate(existing);
    public bool Confirm(string title, string message) => ConfirmResult;
    public void ShowError(string title, string message) => Errors.Add(message);
    public void ShowInfo(string title, string message) { }
    public string? PickImage() => ImageToPick;
    /// <summary>En pruebas se omite el editor visual y se usa el archivo tal cual.</summary>
    public string? CropImage(string sourcePath) => sourcePath;
    public string? ExportPath { get; set; }
    public string? ImportPath { get; set; }
    public string? PickExportPath() => ExportPath;
    public string? PickImportPath() => ImportPath;
}

public sealed class SubscriptionEditorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "susc-vm-" + Guid.NewGuid().ToString("N"));
    private readonly DataStore _store;
    private readonly AppData _data = new();
    private readonly FakeDialogs _dialogs = new();

    public SubscriptionEditorTests() => _store = new DataStore(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private SubscriptionEditorViewModel New(Subscription? existing = null) =>
        new(existing, _data, _store, _dialogs);

    private static DateTime Day(int y, int m, int d) => new(y, m, d);

    [Fact]
    public void NewSubscription_Defaults_AreMonthly_WithDefaultAlerts_AndAutomaticRenewal()
    {
        var vm = New();
        vm.ServiceName = "Netflix";
        vm.SaveCommand.Execute(null);

        var s = vm.Result;
        Assert.NotNull(s);
        Assert.Equal(BillingCycle.Monthly, s!.Cycle);
        Assert.Equal(RenewalMode.Automatic, s.Renewal);
        Assert.Equal(AlertMode.Default, s.Alert.Mode);
        Assert.True(s.Alert.Enabled);
        // Vencimiento automático: un periodo después de la contratación, que es el ancla.
        Assert.Equal(s.StartDate, s.AnchorDate);
        Assert.Equal(s.StartDate!.Value.AddMonths(1), s.NextDueDate);
    }

    [Fact]
    public void DueDate_IsOptional_DisabledByDefault_AndFollowsStartDateAndCycle()
    {
        var vm = New();
        Assert.False(vm.UseManualDue);

        vm.StartDate = Day(2026, 1, 31);
        vm.StartDate = DateTime.Today.AddDays(-10); // pasada: el vencimiento salta al siguiente ciclo
        var expected = DateOnly.FromDateTime(DateTime.Today.AddDays(-10)).AddMonths(1);
        Assert.Equal(expected.ToDateTime(TimeOnly.MinValue), vm.DueDate);
        Assert.False(vm.UseManualDue);

        vm.StartDate = Day(2027, 1, 31);
        vm.Cycle = vm.CycleOptions.First(o => o.Value == BillingCycle.Annual);
        Assert.Equal(Day(2028, 1, 31), vm.DueDate);

        vm.ServiceName = "Netflix";
        vm.SaveCommand.Execute(null);
        Assert.Equal(new DateOnly(2028, 1, 31), vm.Result!.NextDueDate);
        Assert.Equal(new DateOnly(2027, 1, 31), vm.Result.AnchorDate);
    }

    [Fact]
    public void DueDate_Manual_UsesTheGivenDate_AndSettingItEnablesManualMode()
    {
        var vm = New();
        vm.ServiceName = "Netflix";
        vm.DueDate = Day(2027, 5, 20);
        Assert.True(vm.UseManualDue);
        vm.SaveCommand.Execute(null);

        Assert.Equal(new DateOnly(2027, 5, 20), vm.Result!.NextDueDate);
        Assert.Equal(new DateOnly(2027, 5, 20), vm.Result.AnchorDate);
    }

    [Fact]
    public void DueDate_Manual_Empty_ShowsError_ButAutomaticDoesNot()
    {
        var vm = New();
        vm.ServiceName = "Netflix";
        vm.UseManualDue = true;
        vm.DueDate = null;
        vm.SaveCommand.Execute(null);
        Assert.Null(vm.Result);
        Assert.True(vm.HasError);

        vm.UseManualDue = false; // vuelve al cálculo automático
        Assert.NotNull(vm.DueDate);
        vm.SaveCommand.Execute(null);
        Assert.NotNull(vm.Result);
    }

    [Fact]
    public void ExistingSubscription_DueDate_StartsDisabled_ShowsCurrentValue_AndRecomputesOnCycleChange()
    {
        var existing = new Subscription
        {
            ServiceName = "Spotify", Cycle = BillingCycle.Monthly,
            StartDate = new DateOnly(2026, 12, 31),
            NextDueDate = new DateOnly(2027, 1, 31), AnchorDate = new DateOnly(2026, 12, 31)
        };
        var vm = New(existing);
        Assert.False(vm.UseManualDue);
        Assert.Equal(Day(2027, 1, 31), vm.DueDate);

        vm.Cycle = vm.CycleOptions.First(o => o.Value == BillingCycle.Annual);
        Assert.NotEqual(Day(2027, 1, 31), vm.DueDate);
        Assert.False(vm.UseManualDue);
    }

    [Fact]
    public void Save_WithoutServiceName_ShowsError()
    {
        var vm = New();
        vm.ServiceName = "  ";
        vm.SaveCommand.Execute(null);

        Assert.Null(vm.Result);
        Assert.True(vm.HasError);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("abc")]
    [InlineData("1000")]
    public void CustomCycle_RequiresValidNumber(string every)
    {
        var vm = New();
        vm.ServiceName = "X";
        vm.Cycle = vm.CycleOptions.First(c => c.Value == BillingCycle.Custom);
        vm.CustomEveryText = every;
        vm.SaveCommand.Execute(null);

        Assert.Null(vm.Result);
        Assert.True(vm.HasError);
    }

    [Fact]
    public void CustomCycle_IsSaved()
    {
        var vm = New();
        vm.ServiceName = "X";
        vm.Cycle = vm.CycleOptions.First(c => c.Value == BillingCycle.Custom);
        vm.CustomEveryText = "10";
        vm.CustomUnit = vm.UnitOptions.First(u => u.Value == IntervalUnit.Day);
        vm.SaveCommand.Execute(null);

        Assert.Equal(BillingCycle.Custom, vm.Result!.Cycle);
        Assert.Equal(10, vm.Result.CustomEvery);
        Assert.Equal(IntervalUnit.Day, vm.Result.CustomUnit);
    }

    [Fact]
    public void DaysBefore_ParsesList_AndRejectsGarbage()
    {
        var vm = New();
        vm.ServiceName = "X";
        vm.IsModeDays = true;
        vm.DaysText = "1, 7; 3";
        vm.SaveCommand.Execute(null);
        Assert.Equal(new[] { 7, 3, 1 }, vm.Result!.Alert.DaysBefore);

        var bad = New();
        bad.ServiceName = "X";
        bad.IsModeDays = true;
        bad.DaysText = "siete";
        bad.SaveCommand.Execute(null);
        Assert.Null(bad.Result);
        Assert.True(bad.HasError);
    }

    [Fact]
    public void SpecificDate_MustNotBeAfterDueDate()
    {
        var vm = New();
        vm.ServiceName = "X";
        vm.DueDate = Day(2027, 3, 10);
        vm.IsModeDate = true;
        vm.SpecificDate = Day(2027, 3, 11);
        vm.SaveCommand.Execute(null);
        Assert.Null(vm.Result);

        vm.SpecificDate = Day(2027, 3, 5);
        vm.SaveCommand.Execute(null);
        Assert.Equal(new DateOnly(2027, 3, 5), vm.Result!.Alert.SpecificDate);
        Assert.Equal(AlertMode.SpecificDate, vm.Result.Alert.Mode);
    }

    [Theory]
    [InlineData("25:00", false)]
    [InlineData("9am", false)]
    [InlineData("18:30", true)]
    [InlineData("", true)]
    public void AlertTime_IsValidated(string text, bool valid)
    {
        var vm = New();
        vm.ServiceName = "X";
        vm.TimeText = text;
        vm.SaveCommand.Execute(null);
        Assert.Equal(valid, vm.Result is not null);
    }

    [Fact]
    public void Benefits_AreParsed_AndMoneyRequiresCurrency()
    {
        var vm = New();
        vm.ServiceName = "X";
        var tokens = new BenefitEditorItem { Kind = BenefitKind.Tokens, AmountText = "1000000", Note = "por mes" };
        var money = new BenefitEditorItem { Kind = BenefitKind.Money, AmountText = "10" };
        vm.Benefits.Add(tokens);
        vm.Benefits.Add(money);
        vm.SaveCommand.Execute(null);
        Assert.Null(vm.Result); // falta la moneda

        money.Unit = "USD";
        vm.SaveCommand.Execute(null);
        Assert.Equal(2, vm.Result!.Benefits.Count);
        Assert.Equal(1_000_000m, vm.Result.Benefits[0].Amount);
        Assert.Equal("USD", vm.Result.Benefits[1].Unit);
    }

    [Fact]
    public void Editing_WithoutChangingDueDate_KeepsAnchor_SoDay31IsNotLost()
    {
        var existing = new Subscription
        {
            ServiceName = "Gym",
            Cycle = BillingCycle.Monthly,
            AnchorDate = new DateOnly(2027, 1, 31),
            NextDueDate = new DateOnly(2027, 2, 28)
        };
        var vm = New(existing);
        vm.Notes = "nota";
        vm.SaveCommand.Execute(null);

        Assert.Equal(new DateOnly(2027, 1, 31), vm.Result!.AnchorDate);
        Assert.Equal(new DateOnly(2027, 2, 28), vm.Result.NextDueDate);
    }

    [Fact]
    public void Editing_DueDate_ResetsAnchor_AndFiredAlerts()
    {
        var existing = new Subscription
        {
            ServiceName = "Gym",
            AnchorDate = new DateOnly(2027, 1, 31),
            NextDueDate = new DateOnly(2027, 2, 28),
            FiredAlerts = { "20270228:7" }
        };
        var vm = New(existing);
        vm.DueDate = Day(2027, 3, 15);
        vm.SaveCommand.Execute(null);

        Assert.Equal(new DateOnly(2027, 3, 15), vm.Result!.AnchorDate);
        Assert.Empty(vm.Result.FiredAlerts);
        // el original no se modifica hasta confirmar
        Assert.Equal(new DateOnly(2027, 2, 28), existing.NextDueDate);
    }

    [Fact]
    public void Stopped_AndCard_AreSaved()
    {
        var card = new PaymentCard { Brand = "Visa", Last4 = "1111", Bank = "Banco X" };
        _data.Cards.Add(card);

        var vm = New();
        vm.ServiceName = "X";
        vm.IsStopped = true;
        Assert.Equal("Visa •••• 1111 · Banco X", vm.CardOptions.First(c => c.Value == card.Id).Label);
        vm.Card = vm.CardOptions.First(c => c.Value == card.Id);
        vm.SaveCommand.Execute(null);

        Assert.Equal(RenewalMode.Stopped, vm.Result!.Renewal);
        Assert.Equal(card.Id, vm.Result.CardId);
    }

    [Fact]
    public void Editing_PreservesAutomaticRenewal_IgnoringRadioUncheck()
    {
        var due = DateOnly.FromDateTime(DateTime.Today).AddMonths(1);
        var existing = new Subscription
        {
            ServiceName = "Netflix",
            Renewal = RenewalMode.Automatic,
            NextDueDate = due,
            AnchorDate = due,
            Price = 15
        };
        var vm = New(existing);
        Assert.True(vm.IsAutomatic);
        Assert.False(vm.IsStopped);

        // WPF GroupName escribe false al desmarcar el radio; no debe cambiar el modo.
        vm.IsAutomatic = false;
        Assert.True(vm.IsAutomatic);

        vm.SaveCommand.Execute(null);
        Assert.Equal(RenewalMode.Automatic, vm.Result!.Renewal);
    }

    [Fact]
    public void Editing_CanSwitchToStopped_AndBack()
    {
        var due = DateOnly.FromDateTime(DateTime.Today).AddMonths(1);
        var existing = new Subscription
        {
            ServiceName = "Netflix",
            Renewal = RenewalMode.Automatic,
            NextDueDate = due,
            AnchorDate = due
        };
        var vm = New(existing);
        vm.IsStopped = true;
        Assert.False(vm.IsAutomatic);
        vm.IsAutomatic = true;
        Assert.True(vm.IsAutomatic);
        vm.SaveCommand.Execute(null);
        Assert.Equal(RenewalMode.Automatic, vm.Result!.Renewal);
    }

    [Fact]
    public void Promo_PlanUpgrade_SavesBothPlans_AndSyncsSubscriptionPlan()
    {
        var vm = New();
        vm.ServiceName = "Stream";
        vm.PlanName = "Basic";
        vm.PriceText = "10";
        vm.Promos.Add(new PromoEditorItem(vm.UnitOptions[2], vm.PriceBasisOptions[0], vm.FreePhaseOptions[0])
        {
            Kind = PriceRuleKind.PlanUpgrade,
            UpgradePlan = "Pro",
            AfterPlan = "Basic",
            DurationText = "3"
        });
        vm.SaveCommand.Execute(null);
        Assert.False(vm.HasError);
        var rule = Assert.Single(vm.Result!.PriceRules);
        Assert.Equal("Pro", rule.UpgradePlanName);
        Assert.Equal("Basic", rule.AfterPlanName);
        Assert.Equal("Basic", vm.Result.PlanName);
    }

    [Fact]
    public void Image_IsImported_ReplacedAndCleanedUp()
    {
        var png1 = Path.Combine(_dir, "a.png");
        var png2 = Path.Combine(_dir, "b.png");
        File.WriteAllBytes(png1, new byte[] { 1 });
        File.WriteAllBytes(png2, new byte[] { 2 });

        // La imagen no es decodificable (bytes de prueba), así que se rechaza y no queda basura.
        _dialogs.ImageToPick = png1;
        var vm = New();
        vm.ServiceName = "X";
        vm.PickImageCommand.Execute(null);

        Assert.True(vm.HasError);
        Assert.Empty(Directory.GetFiles(_store.ImagesDirectory));
    }

    [Fact]
    public void ImportedImage_IsDeletedWhenEditorIsCancelled()
    {
        var existing = new Subscription { ServiceName = "X", ImageFile = _store.ImportImage(MakePng()) };
        var vm = New(existing);

        _dialogs.ImageToPick = MakePng();
        vm.PickImageCommand.Execute(null);
        Assert.Equal(2, Directory.GetFiles(_store.ImagesDirectory).Length);

        vm.CancelCommand.Execute(null);
        var remaining = Assert.Single(Directory.GetFiles(_store.ImagesDirectory));
        Assert.Equal(existing.ImageFile, Path.GetFileName(remaining));
    }

    [Fact]
    public void ReplacingImage_DeletesTheOldOne_OnSave()
    {
        var existing = new Subscription { ServiceName = "X", ImageFile = _store.ImportImage(MakePng()) };
        var old = existing.ImageFile;
        var vm = New(existing);

        _dialogs.ImageToPick = MakePng();
        vm.PickImageCommand.Execute(null);
        vm.SaveCommand.Execute(null);

        Assert.NotEqual(old, vm.Result!.ImageFile);
        Assert.Null(_store.GetImagePath(old));
        Assert.NotNull(_store.GetImagePath(vm.Result.ImageFile));
    }

    private string MakePng()
    {
        // PNG 1x1 válido
        var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path, bytes);
        return path;
    }
}

public sealed class CardEditorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "susc-card-" + Guid.NewGuid().ToString("N"));
    private readonly DataStore _store;
    private readonly FakeDialogs _dialogs = new();

    public CardEditorTests() => _store = new DataStore(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private CardEditorViewModel New(PaymentCard? existing = null) =>
        new(existing, new AppSettings(), _store, _dialogs);

    [Theory]
    [InlineData("123", false)]
    [InlineData("12345", false)]
    [InlineData("12a4", false)]
    [InlineData("1234", true)]
    [InlineData("0005", true)]
    public void Last4_MustBeExactlyFourDigits(string last4, bool valid)
    {
        var vm = New();
        vm.Last4 = last4;
        vm.SaveCommand.Execute(null);
        Assert.Equal(valid, vm.Result is not null);
    }

    [Fact]
    public void DefaultBrands_AreTheFourRequested_AndCustomBrandIsAllowed()
    {
        var vm = New();
        Assert.Equal(new[] { "Visa", "Mastercard", "Diners", "American Express" }, vm.Brands);

        vm.Brand = "Discover";
        vm.Last4 = "9999";
        vm.Bank = "Banco X";
        vm.IsDebit = true;
        vm.Month = 2;
        vm.Year = 2030;
        vm.AlertDaysText = "45";
        vm.SaveCommand.Execute(null);

        var c = vm.Result!;
        Assert.Equal("Discover", c.Brand);
        Assert.Equal(CardKind.Debit, c.Kind);
        Assert.Equal(45, c.AlertDaysBefore);
        Assert.Equal(new DateOnly(2030, 2, 28), c.ExpiryDate);
    }

    [Fact]
    public void ChangingExpiry_ClearsFiredAlerts()
    {
        var card = new PaymentCard { Last4 = "1234", ExpiryMonth = 5, ExpiryYear = 2027, FiredAlerts = { "card:202705:30" } };
        var vm = New(card);
        vm.Year = 2030;
        vm.SaveCommand.Execute(null);
        Assert.Empty(vm.Result!.FiredAlerts);
    }

    [Fact]
    public void StartDate_SetsAlertElevenMonthsLater()
    {
        var vm = New();
        vm.Last4 = "4242";
        vm.StartDate = new DateTime(2026, 1, 15);
        Assert.Equal(new DateTime(2026, 12, 15), vm.StartAlertDate);

        vm.StartAlertMessage = "Revisar cupo";
        vm.SaveCommand.Execute(null);

        Assert.Equal(new DateOnly(2026, 1, 15), vm.Result!.StartDate);
        Assert.Equal(new DateOnly(2026, 12, 15), vm.Result.StartAlertDate);
        Assert.Equal("Revisar cupo", vm.Result.StartAlertMessage);
    }

    [Fact]
    public void PickImage_ImportsAndSavesOnCard()
    {
        var png = WriteTinyPng();
        _dialogs.ImageToPick = png;

        var vm = New();
        vm.Last4 = "4242";
        vm.PickImageCommand.Execute(null);
        Assert.True(vm.HasImage);
        vm.SaveCommand.Execute(null);

        Assert.False(string.IsNullOrWhiteSpace(vm.Result!.ImageFile));
        Assert.True(File.Exists(_store.GetImagePath(vm.Result.ImageFile)));
    }

    [Fact]
    public void CancelAfterPick_DiscardsPendingImage()
    {
        var png = WriteTinyPng();
        _dialogs.ImageToPick = png;

        var vm = New();
        vm.Last4 = "4242";
        vm.PickImageCommand.Execute(null);
        var pending = Directory.GetFiles(_store.ImagesDirectory).Single();
        vm.CancelCommand.Execute(null);
        vm.OnWindowClosed();

        Assert.False(File.Exists(pending));
    }

    private string WriteTinyPng()
    {
        var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path, bytes);
        return path;
    }
}

public sealed class CertificateEditorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "susc-cert-" + Guid.NewGuid().ToString("N"));
    private readonly DataStore _store;
    private readonly FakeDialogs _dialogs = new();

    public CertificateEditorTests() => _store = new DataStore(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Save_RequiresNameAndExpiry_AndKeepsImage()
    {
        var vm = new CertificateEditorViewModel(null, new AppSettings(), _store, _dialogs);
        vm.SaveCommand.Execute(null);
        Assert.Null(vm.Result);

        vm.Name = "Firma";
        vm.Issuer = "ACME";
        vm.ExpiryDate = new DateTime(2027, 6, 1);
        vm.AlertDaysText = "14";
        _dialogs.ImageToPick = WriteTinyPng();
        vm.PickImageCommand.Execute(null);
        vm.SaveCommand.Execute(null);

        Assert.Equal("Firma", vm.Result!.Name);
        Assert.Equal("ACME", vm.Result.Issuer);
        Assert.Equal(new DateOnly(2027, 6, 1), vm.Result.ExpiryDate);
        Assert.Equal(14, vm.Result.AlertDaysBefore);
        Assert.False(string.IsNullOrWhiteSpace(vm.Result.ImageFile));
        Assert.NotNull(_store.GetImagePath(vm.Result.ImageFile));
    }

    private string WriteTinyPng()
    {
        var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path, bytes);
        return path;
    }
}

public sealed class MainViewModelTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "susc-main-" + Guid.NewGuid().ToString("N"));
    private readonly FakeDialogs _dialogs = new();

    public void Dispose()
    {
        foreach (var vm in _created) vm.Dispose();
        Suscripciones.Core.Localization.Loc.SetLanguage("es");
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private readonly List<MainViewModel> _created = new();

    private MainViewModel Create()
    {
        var vm = new MainViewModel(new DataStore(_dir), _dialogs);
        _created.Add(vm);
        return vm;
    }

    private static Subscription Sub(string name, int daysFromToday, RenewalMode renewal = RenewalMode.Automatic)
    {
        var due = DateOnly.FromDateTime(DateTime.Today).AddDays(daysFromToday);
        return new Subscription { ServiceName = name, NextDueDate = due, AnchorDate = due, Renewal = renewal, Price = 10 };
    }

    [Fact]
    public void AddSubscription_PersistsToDisk()
    {
        var vm = Create();
        _dialogs.OnEditSubscription = _ => Sub("Spotify", 20);

        vm.AddSubscriptionCommand.Execute(null);

        Assert.Single(vm.Subscriptions);
        var reloaded = Create();
        Assert.Equal("Spotify", Assert.Single(reloaded.Data.Subscriptions).ServiceName);
    }

    [Fact]
    public void RunAlertCheck_RaisesNotice_OncePerCycle_AndLogsIt()
    {
        var vm = Create();
        // vence en 3 días: el aviso por defecto (7 días) ya debería haberse emitido, salvo que sea antes de la hora configurada
        var s = Sub("Netflix", 3);
        s.Alert.TimeOfDay = new TimeOnly(0, 0);
        vm.Data.Subscriptions.Add(s);

        var raised = new List<AlertNotice>();
        vm.NoticesRaised += n => raised.AddRange(n);

        vm.RunAlertCheck();
        vm.RunAlertCheck();

        var notice = Assert.Single(raised);
        Assert.Contains("Netflix", notice.Message);
        Assert.Single(vm.Data.AlertLog);
        Assert.Single(vm.AlertLog);
    }

    [Fact]
    public void RunAlertCheck_RollsAutomaticSubscriptionsForward()
    {
        var vm = Create();
        var s = Sub("Gym", -3);
        s.Cycle = BillingCycle.Weekly;
        vm.Data.Subscriptions.Add(s);

        vm.RunAlertCheck();

        Assert.True(s.NextDueDate >= DateOnly.FromDateTime(DateTime.Today));
    }

    [Fact]
    public void ToggleRenewal_FlipsMode_AndExpiredReactivationRollsForward()
    {
        var vm = Create();
        var s = Sub("Old", -40, RenewalMode.Stopped);
        s.Cycle = BillingCycle.Monthly;
        vm.Data.Subscriptions.Add(s);
        vm.Refresh();

        var item = Assert.Single(vm.Subscriptions);
        Assert.True(item.IsExpired);

        vm.ToggleRenewalCommand.Execute(item);

        Assert.Equal(RenewalMode.Automatic, s.Renewal);
        Assert.True(s.NextDueDate >= DateOnly.FromDateTime(DateTime.Today));
    }

    [Fact]
    public void DeleteCard_UnlinksSubscriptions()
    {
        var vm = Create();
        var card = new PaymentCard { Brand = "Visa", Last4 = "4242" };
        vm.Data.Cards.Add(card);
        var s = Sub("X", 10);
        s.CardId = card.Id;
        vm.Data.Subscriptions.Add(s);
        vm.Refresh();

        vm.DeleteCardCommand.Execute(Assert.Single(vm.Cards));

        Assert.Empty(vm.Data.Cards);
        Assert.Null(s.CardId);
    }

    [Fact]
    public void DeleteSubscription_RequiresConfirmation()
    {
        var vm = Create();
        vm.Data.Subscriptions.Add(Sub("X", 10));
        vm.Refresh();

        _dialogs.ConfirmResult = false;
        vm.DeleteSubscriptionCommand.Execute(vm.Subscriptions[0]);
        Assert.Single(vm.Data.Subscriptions);

        _dialogs.ConfirmResult = true;
        vm.DeleteSubscriptionCommand.Execute(vm.Subscriptions[0]);
        Assert.Empty(vm.Data.Subscriptions);
    }

    [Fact]
    public void NewCardBrand_IsRegisteredInSettings()
    {
        var vm = Create();
        _dialogs.OnEditCard = _ => new PaymentCard { Brand = "Discover", Last4 = "1234" };

        vm.AddCardCommand.Execute(null);

        Assert.Contains("Discover", vm.Data.Settings.CardBrands);
    }

    [Fact]
    public void AddAndDeleteCertificate()
    {
        var vm = Create();
        _dialogs.OnEditCertificate = _ => new Certificate { Name = "Firma", ExpiryDate = new DateOnly(2027, 1, 1) };

        vm.AddCertificateCommand.Execute(null);
        Assert.Equal("Firma", Assert.Single(vm.Data.Certificates).Name);
        Assert.Single(vm.Certificates);

        vm.DeleteCertificateCommand.Execute(Assert.Single(vm.Certificates));
        Assert.Empty(vm.Data.Certificates);
        Assert.Empty(vm.Certificates);
    }

    [Fact]
    public void Summary_NextMonth_SeparatesCycles_IgnoresStoppedAndDoesNotAverageAnnual()
    {
        var vm = Create();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var nextMonthDue = new DateOnly(today.Year, today.Month, 1).AddMonths(1).AddDays(4);

        var monthly = Sub("A", 10);
        monthly.Price = 10;
        monthly.AnchorDate = nextMonthDue;
        monthly.NextDueDate = nextMonthDue;

        var annual = Sub("B", 10);
        annual.Price = 120;
        annual.Cycle = BillingCycle.Annual;
        annual.AnchorDate = nextMonthDue;
        annual.NextDueDate = nextMonthDue;

        var stopped = Sub("C", 10, RenewalMode.Stopped);
        stopped.Price = 999;
        stopped.AnchorDate = nextMonthDue;
        stopped.NextDueDate = nextMonthDue;

        vm.Data.Subscriptions.AddRange(new[] { monthly, annual, stopped });
        vm.Refresh();

        // 10 + 120 (sin /12); la detenida no cuenta en el próximo mes
        Assert.Contains("130", vm.MonthlyTotalText);
        Assert.Contains("120", vm.MonthlyBreakdownText);
        Assert.Equal("3", vm.ActiveCountText);
    }

    [Fact]
    public void Filter_ByRenewalState_AndSearch()
    {
        var vm = Create();
        vm.Data.Subscriptions.Add(Sub("Alpha", 10));
        vm.Data.Subscriptions.Add(Sub("Beta", 10, RenewalMode.Stopped));
        vm.Refresh();

        vm.Filter = vm.FilterOptions.First(o => o.Value == SubscriptionFilter.Stopped);
        Assert.Equal("Beta", Assert.Single(vm.SubscriptionsView.Cast<SubscriptionItemViewModel>()).ServiceName);

        vm.Filter = vm.FilterOptions[0];
        vm.SearchText = "alp";
        Assert.Equal("Alpha", Assert.Single(vm.SubscriptionsView.Cast<SubscriptionItemViewModel>()).ServiceName);
    }

    [Fact]
    public void Filter_ByCard()
    {
        var vm = Create();
        var visa = new PaymentCard { Brand = "Visa", Last4 = "1111", Bank = "Banco X" };
        var master = new PaymentCard { Brand = "Mastercard", Last4 = "2222" };
        vm.Data.Cards.Add(visa);
        vm.Data.Cards.Add(master);
        var a = Sub("Alpha", 10);
        a.CardId = visa.Id;
        var b = Sub("Beta", 10);
        b.CardId = master.Id;
        var c = Sub("Gamma", 10);
        vm.Data.Subscriptions.Add(a);
        vm.Data.Subscriptions.Add(b);
        vm.Data.Subscriptions.Add(c);
        vm.Refresh();

        Assert.Equal("Visa •••• 1111 · Banco X", vm.CardFilterOptions.First(o => o.CardId == visa.Id).Label);
        vm.CardFilter = vm.CardFilterOptions.First(o => o.CardId == visa.Id);
        Assert.Equal("Alpha", Assert.Single(vm.SubscriptionsView.Cast<SubscriptionItemViewModel>()).ServiceName);

        vm.CardFilter = vm.CardFilterOptions.First(o => o.Kind == CardFilterKind.None);
        Assert.Equal("Gamma", Assert.Single(vm.SubscriptionsView.Cast<SubscriptionItemViewModel>()).ServiceName);
    }

    [Fact]
    public void SelectTheme_PersistsThemeIdWithoutSavingOtherSettingsForm()
    {
        var vm = Create();
        var emerald = vm.Settings.ThemeOptions.First(t => t.Id == ThemeIds.Emerald);

        vm.Settings.SelectThemeCommand.Execute(emerald);

        Assert.Equal(ThemeIds.Emerald, vm.Data.Settings.ThemeId);
        var reloaded = Create();
        Assert.Equal(ThemeIds.Emerald, reloaded.Data.Settings.ThemeId);
        Assert.Equal(ThemeIds.Emerald, reloaded.Settings.SelectedThemeId);
    }

    [Fact]
    public void CopyTheme_CreatesEditableCustomFromPreset()
    {
        var vm = Create();
        var electric = vm.Settings.ThemeOptions.First(t => t.Id == ThemeIds.ElectricBlue);
        vm.Settings.SelectThemeCommand.Execute(electric);

        Assert.Empty(vm.Data.Settings.CustomThemes);
        vm.Settings.CopyThemeCommand.Execute(null);

        var copy = Assert.Single(vm.Data.Settings.CustomThemes);
        Assert.Equal(copy.Id, vm.Data.Settings.ThemeId);
        Assert.True(vm.Settings.IsEditingCustom);
        Assert.Equal("#0EA5E9", copy.CardBackgroundHex);
        Assert.Equal("#0F766E", copy.RenewalChipHex);
        Assert.Equal("#9A3412", copy.DaysBadgeHex);
        Assert.Equal("#FFFFFF", copy.DaysBadgeTextHex);
        Assert.Equal("#9F1239", copy.CriticalBadgeHex);
        Assert.Equal("#FFFFFF", copy.CriticalBadgeTextHex);
        Assert.False(copy.IsDark);
    }

    [Fact]
    public void SaveCustomTheme_PersistsRenewalColor()
    {
        var vm = Create();
        vm.Settings.AddCustomThemeCommand.Execute(null);
        vm.Settings.CustomRenewalHex = "#9A3412";
        vm.Settings.CustomDaysBadgeHex = "#7F1D1D";
        vm.Settings.CustomDaysBadgeTextHex = "#FFFFFF";
        vm.Settings.SaveCustomThemeCommand.Execute(null);

        var saved = Assert.Single(vm.Data.Settings.CustomThemes);
        Assert.Equal("#9A3412", saved.RenewalChipHex);
        Assert.Equal("#7F1D1D", saved.DaysBadgeHex);
        Assert.Equal("#FFFFFF", saved.DaysBadgeTextHex);

        var reloaded = Create();
        var loaded = Assert.Single(reloaded.Data.Settings.CustomThemes);
        Assert.Equal("#9A3412", loaded.RenewalChipHex);
        Assert.Equal("#7F1D1D", loaded.DaysBadgeHex);
        Assert.Equal("#FFFFFF", loaded.DaysBadgeTextHex);
    }
}

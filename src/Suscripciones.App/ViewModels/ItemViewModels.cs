using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Imaging;
using Suscripciones.App.Services;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.App.ViewModels;

public enum Urgency
{
    Normal,
    Soon,
    Today,
    Expired
}

public static class Format
{
    public static string Date(DateOnly d) => d.ToString("d", Loc.Culture);

    public static string Number(decimal value) =>
        value == decimal.Truncate(value)
            ? value.ToString("N0", Loc.Culture)
            : value.ToString("N2", Loc.Culture);

    public static string Money(decimal amount, string currency) =>
        $"{amount.ToString("N2", Loc.Culture)} {currency}".Trim();

    public static string Benefit(PlanBenefit b)
    {
        var text = b.Kind switch
        {
            BenefitKind.Tokens => Loc.T("Benefit_TokensFmt", Number(b.Amount)),
            BenefitKind.Credits => Loc.T("Benefit_CreditsFmt", Number(b.Amount)),
            BenefitKind.Money => Money(b.Amount, b.Unit),
            _ => $"{Number(b.Amount)} {b.Unit}".Trim()
        };
        return string.IsNullOrWhiteSpace(b.Note) ? text : $"{text} {b.Note.Trim()}";
    }

    public static string CycleSuffix(Subscription s)
    {
        if (s.Kind == SubscriptionKind.Lifetime || !s.HasSchedule) return Loc.T("Suffix_Lifetime");
        return s.Cycle switch
        {
            BillingCycle.Weekly => Loc.T("Suffix_Weekly"),
            BillingCycle.Biweekly => Loc.T("Suffix_Biweekly"),
            BillingCycle.Monthly => Loc.T("Suffix_Monthly"),
            BillingCycle.Bimonthly => Loc.T("Suffix_Bimonthly"),
            BillingCycle.Quarterly => Loc.T("Suffix_Quarterly"),
            BillingCycle.Semiannual => Loc.T("Suffix_Semiannual"),
            BillingCycle.Annual => Loc.T("Suffix_Annual"),
            _ => Loc.T("Suffix_Custom", LowerFirst(BillingCalendar.Describe(s)))
        };
    }

    public static string LowerFirst(string text) =>
        text.Length == 0 ? text : char.ToLower(text[0], Loc.Culture) + text[1..];
}

/// <summary>Presentación de una suscripción en la lista principal.</summary>
public sealed class SubscriptionItemViewModel : ObservableObject
{
    private readonly AppData _data;
    private readonly DataStore _store;

    public SubscriptionItemViewModel(Subscription model, AppData data, DataStore store)
    {
        Model = model;
        _data = data;
        _store = store;
        Refresh();
    }

    public Subscription Model { get; }

    public Guid Id => Model.Id;
    public string ServiceName => Model.ServiceName;
    public string Initial => string.IsNullOrWhiteSpace(Model.ServiceName) ? "?" : Model.ServiceName.Trim()[..1].ToUpperInvariant();
    public DateOnly DueDate => Model.NextDueDate;

    public BitmapSource? Image { get; private set; }
    public bool HasImage => Image is not null;

    public string PlanText { get; private set; } = "";
    public bool HasPlan => !string.IsNullOrWhiteSpace(PlanText);
    public string Subtitle { get; private set; } = "";
    public string PriceText { get; private set; } = "";
    public string CycleText { get; private set; } = "";
    public string DueText { get; private set; } = "";
    public string DaysLeftText { get; private set; } = "";
    public Urgency Urgency { get; private set; }
    public string RenewalText { get; private set; } = "";
    public bool IsAutomatic => Model.Renewal == RenewalMode.Automatic && Model.HasSchedule && Model.Kind != SubscriptionKind.Lifetime;
    public string ToggleRenewalTooltip => Loc.T(IsAutomatic ? "Tip_StopRenewal" : "Tip_ResumeRenewal");
    public string CardText { get; private set; } = "";
    public bool HasCard { get; private set; }
    public Guid? CardId { get; private set; }
    public string AlertText { get; private set; } = "";
    public string BenefitsText { get; private set; } = "";
    public bool HasBenefits => BenefitChips.Count > 0;
    public IReadOnlyList<string> BenefitChips { get; private set; } = Array.Empty<string>();
    public string DetailsTooltip { get; private set; } = "";
    public bool HasDetails => DetailsTooltip.Length > 0;
    public bool IsExpired { get; private set; }
    public bool HasSchedule { get; private set; }
    public bool HasLinks => Model.Links.Count > 0;
    public bool HasAccount => !string.IsNullOrWhiteSpace(Model.AccountLogin);
    public string AccountText { get; private set; } = "";
    public IReadOnlyList<SubscriptionLink> Links => Model.Links;
    public string KindText { get; private set; } = "";
    public bool CanToggleRenewal => Model.HasSchedule && Model.Kind != SubscriptionKind.Lifetime;

    public void Refresh()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var state = Model.GetState(today);
        IsExpired = state == SubscriptionState.Expired;
        HasSchedule = Model.HasSchedule && Model.Kind != SubscriptionKind.Lifetime;
        var days = HasSchedule ? Model.NextDueDate.DayNumber - today.DayNumber : 0;
        var renew = Model.IsRenewalSchedule;

        Image = ImageLoader.Load(_store.GetImagePath(Model.ImageFile));

        var effectivePlan = PriceSchedule.EffectivePlanName(Model, today);
        PlanText = effectivePlan;
        KindText = Model.Kind switch
        {
            SubscriptionKind.Free => Loc.T("Kind_Free"),
            SubscriptionKind.Lifetime => Loc.T("Kind_Lifetime"),
            SubscriptionKind.Undefined => Loc.T("Kind_Undefined"),
            _ => ""
        };
        var parts = new List<string> { BillingCalendar.Describe(Model) };
        if (!string.IsNullOrWhiteSpace(KindText)) parts.Insert(0, KindText);
        if (!string.IsNullOrWhiteSpace(Model.SubscribedVia)) parts.Add(Loc.T("Sub_ViaFmt", Model.SubscribedVia.Trim()));
        Subtitle = string.Join(" · ", parts);

        AccountText = Model.AccountLogin.Trim();

        var period = HasSchedule
            ? PriceSchedule.ForDue(Model, Model.NextDueDate)
            : new PeriodPrice(Model.Price, false, Model.Kind == SubscriptionKind.Free, null);

        if (Model.Kind == SubscriptionKind.Lifetime)
        {
            PriceText = Model.Price > 0 ? Format.Money(Model.Price, Model.Currency) : Loc.T("Price_None");
            CycleText = Loc.T("Suffix_Lifetime");
        }
        else if (period.Skipped)
        {
            PriceText = Loc.T("Price_Skipped");
            CycleText = Format.CycleSuffix(Model);
        }
        else if (period.Free || (Model.Kind == SubscriptionKind.Free && period.Amount <= 0))
        {
            PriceText = Loc.T("Price_Free");
            var regular = PriceSchedule.RegularAmount(Model);
            if (regular > 0 && PriceSchedule.HasActivePromo(Model, today))
                PriceText += " → " + Format.Money(regular, Model.Currency);
            CycleText = HasSchedule ? Format.CycleSuffix(Model) : "";
        }
        else if (period.Amount > 0)
        {
            PriceText = Format.Money(period.Amount, Model.Currency);
            if (period.PercentOff is { } pct && pct > 0)
                PriceText += " (−" + pct.ToString("0.##", Loc.Culture) + "%)";
            if (period.RegularAmount is { } reg && reg > period.Amount && PriceSchedule.HasActivePromo(Model, today))
                PriceText += " → " + Format.Money(reg, Model.Currency);
            CycleText = Format.CycleSuffix(Model);
        }
        else
        {
            PriceText = Loc.T("Price_None");
            CycleText = "";
        }

        if (!HasSchedule)
        {
            DueText = Loc.T("Due_Lifetime");
            DaysLeftText = Loc.T("Days_Lifetime");
            Urgency = Urgency.Normal;
        }
        else
        {
            DueText = Loc.T(
                state == SubscriptionState.Expired ? "Due_Ended"
                : renew ? "Due_Renews"
                : "Due_Ends",
                Format.Date(Model.NextDueDate));

            DaysLeftText = state switch
            {
                SubscriptionState.Expired => days == -1 ? Loc.T("Days_ExpiredYesterday") : Loc.T("Days_ExpiredAgo", -days),
                _ when days == 0 => Loc.T(renew ? "Days_RenewsToday" : "Days_EndsToday"),
                _ when days == 1 => Loc.T(renew ? "Days_RenewsTomorrow" : "Days_EndsTomorrow"),
                _ => Loc.T(renew ? "Days_RenewsInDays" : "Days_EndsInDays", days)
            };

            var offsets = AlertEngine.GetEffectiveOffsets(Model, _data.Settings);
            var soonThreshold = offsets.Count > 0 ? Math.Max(offsets.Max(), 1) : AlertEngine.AttentionDays;
            Urgency = state == SubscriptionState.Expired ? Urgency.Expired
                : days <= 0 ? Urgency.Today
                : days <= soonThreshold ? Urgency.Soon
                : Urgency.Normal;
        }

        RenewalText = Model.Kind == SubscriptionKind.Lifetime ? Loc.T("Renewal_Lifetime")
            : Model.Kind == SubscriptionKind.Free && Model.Price <= 0 && Model.PriceRules.Count == 0 ? Loc.T("Renewal_Free")
            : state switch
            {
                SubscriptionState.Active => Loc.T("Renewal_Auto"),
                SubscriptionState.Ending => Loc.T("Renewal_Stopped"),
                _ => Loc.T("Renewal_Finished")
            };

        var card = _data.Cards.FirstOrDefault(c => c.Id == Model.CardId);
        HasCard = card is not null;
        CardId = Model.CardId;
        CardText = card is null ? "" : $"{card.Brand} •••• {card.Last4}" + (string.IsNullOrWhiteSpace(card.Bank) ? "" : $" · {card.Bank}");

        AlertText = AlertEngine.Describe(Model, _data.Settings);
        var chips = Model.Benefits.Select(Format.Benefit).ToList();
        chips.AddRange(PriceSchedule.DescribeRules(Model, today));
        BenefitChips = chips;
        BenefitsText = string.Join(" · ", BenefitChips);

        var tip = new List<string>();
        if (!string.IsNullOrWhiteSpace(Model.PlanFeatures)) tip.Add(Loc.T("Tip_PlanFeatures", Model.PlanFeatures.Trim()));
        if (PriceSchedule.PromoPriceSummary(Model, today) is { } promoSummary)
            tip.Add(promoSummary);
        else
        {
            var afterPlan = PriceSchedule.AfterPromoPlanName(Model);
            if (PriceSchedule.HasActivePromo(Model, today)
                && !string.IsNullOrWhiteSpace(afterPlan)
                && !string.Equals(effectivePlan, afterPlan, StringComparison.OrdinalIgnoreCase))
                tip.Add(Loc.T("Tip_PromoPlan", effectivePlan, afterPlan));
        }
        if (HasAccount) tip.Add(Loc.T("Tip_Account", AccountText));
        if (Model.StartDate is { } start) tip.Add(Loc.T("Tip_StartedOn", Format.Date(start)));
        if (!string.IsNullOrWhiteSpace(Model.Notes)) tip.Add(Loc.T("Tip_Notes", Model.Notes.Trim()));
        DetailsTooltip = string.Join("\n\n", tip);

        Raise(string.Empty);
    }
}

/// <summary>Presentación de una tarjeta.</summary>
public sealed class CardItemViewModel : ObservableObject
{
    public CardItemViewModel(PaymentCard model, AppData data, DataStore store)
    {
        Model = model;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var days = model.ExpiryDate.DayNumber - today.DayNumber;
        var alertDays = model.AlertDaysBefore ?? data.Settings.CardAlertDays;

        Title = $"{model.Brand} •••• {model.Last4}";
        Initial = string.IsNullOrWhiteSpace(model.Brand) ? "?" : model.Brand.Trim()[..1].ToUpperInvariant();
        Subtitle = string.Join(" · ", new[]
        {
            string.IsNullOrWhiteSpace(model.Bank) ? null : model.Bank,
            Loc.T(model.Kind == CardKind.Credit ? "Kind_Credit" : "Kind_Debit")
        }.Where(x => x is not null));
        ExpiryText = Loc.T("Card_ExpiryFmt", $"{model.ExpiryMonth:00}/{model.ExpiryYear}");
        Urgency = days < 0 ? Urgency.Expired : days <= alertDays ? Urgency.Soon : Urgency.Normal;
        StatusText = days < 0 ? Loc.T("Card_StatusExpired")
            : days == 0 ? Loc.T("Card_StatusToday")
            : days <= 60 ? Loc.T("Card_StatusInDays", days)
            : Loc.T("Card_StatusValid");

        var used = data.Subscriptions.Count(s => s.CardId == model.Id);
        UsageText = used == 0 ? Loc.T("Card_UsageNone") : used == 1 ? Loc.T("Card_UsageOne") : Loc.T("Card_UsageMany", used);
        AlertText = !model.AlertEnabled
            ? Loc.T("Card_AlertOff")
            : Loc.T("Card_AlertDaysFmt", alertDays);
        if (model.StartDate is { } start)
        {
            var alert = model.EffectiveStartAlertDate;
            var extra = Loc.T("Card_StartFmt", start.ToString("d", Loc.Culture));
            if (alert is { } ad)
                extra += " · " + Loc.T("Card_StartAlertFmt", ad.ToString("d", Loc.Culture));
            AlertText += " · " + extra;
        }

        Image = ImageLoader.Load(store.GetImagePath(model.ImageFile));
    }

    public PaymentCard Model { get; }
    public string Title { get; }
    public string Initial { get; }
    public BitmapSource? Image { get; }
    public bool HasImage => Image is not null;
    public string Subtitle { get; }
    public string ExpiryText { get; }
    public string StatusText { get; }
    public Urgency Urgency { get; }
    public string UsageText { get; }
    public string AlertText { get; }
}

/// <summary>Presentación de un certificado.</summary>
public sealed class CertificateItemViewModel
{
    public CertificateItemViewModel(Certificate model, AppData data, DataStore store)
    {
        Model = model;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var days = model.ExpiryDate.DayNumber - today.DayNumber;
        var alertDays = model.AlertDaysBefore ?? data.Settings.CertificateAlertDays;

        Title = string.IsNullOrWhiteSpace(model.Name) ? Loc.T("Cert_Untitled") : model.Name;
        Initial = string.IsNullOrWhiteSpace(model.Name) ? "?" : model.Name.Trim()[..1].ToUpperInvariant();
        Subtitle = string.IsNullOrWhiteSpace(model.Issuer) ? Loc.T("Cert_NoIssuer") : model.Issuer;
        ExpiryText = Loc.T("Cert_ExpiryFmt", model.ExpiryDate.ToString("d", Loc.Culture));
        Urgency = days < 0 ? Urgency.Expired : days <= alertDays ? Urgency.Soon : Urgency.Normal;
        StatusText = days < 0 ? Loc.T("Cert_StatusExpired")
            : days == 0 ? Loc.T("Cert_StatusToday")
            : days <= 60 ? Loc.T("Cert_StatusInDays", days)
            : Loc.T("Cert_StatusValid");
        AlertText = !model.AlertEnabled
            ? Loc.T("Cert_AlertOff")
            : Loc.T("Cert_AlertDaysFmt", alertDays);
        Image = ImageLoader.Load(store.GetImagePath(model.ImageFile));
    }

    public Certificate Model { get; }
    public string Title { get; }
    public string Initial { get; }
    public BitmapSource? Image { get; }
    public bool HasImage => Image is not null;
    public string Subtitle { get; }
    public string ExpiryText { get; }
    public string StatusText { get; }
    public Urgency Urgency { get; }
    public string AlertText { get; }
}

/// <summary>Fila de "próximos vencimientos" (suscripciones, tarjetas y certificados).</summary>
public sealed record UpcomingItem(string Title, string Detail, string DateText, string DaysText, Urgency Urgency, bool IsCard, DateOnly Date);

/// <summary>Entrada del historial de avisos.</summary>
public sealed class AlertLogItem
{
    public AlertLogItem(AlertLogEntry entry)
    {
        Title = entry.Title;
        Message = entry.Message;
        TimeText = entry.Time.ToString("g", Loc.Culture);
        IsCard = entry.IsCard;
    }

    public string Title { get; }
    public string Message { get; }
    public string TimeText { get; }
    public bool IsCard { get; }
}

/// <summary>Fila de la pantalla Atención (avisos activos o ≤3 días).</summary>
public sealed record AttentionItem(
    string Title,
    string Detail,
    string DateText,
    string DaysText,
    Urgency Urgency,
    bool IsCard,
    Guid? SubscriptionId,
    Guid? CardId,
    Guid? CertificateId = null);

/// <summary>Línea de detalle en Estadísticas.</summary>
public sealed record StatsLineItem(
    string DateText,
    string ServiceName,
    string CycleText,
    string AmountText);

/// <summary>Grupo de pagos anuales previstos en un mes.</summary>
public sealed record StatsMonthGroupItem(
    string MonthTitle,
    string TotalsText,
    IReadOnlyList<StatsLineItem> Lines);

/// <summary>Opción del filtro de la lista; el texto cambia con el idioma sin cambiar de instancia.</summary>
public enum CardFilterKind
{
    All,
    None,
    Card
}

/// <summary>Filtro de suscripciones por tarjeta.</summary>
public sealed class CardFilterOption : ObservableObject
{
    private string _label = "";

    public CardFilterOption(CardFilterKind kind, Guid? cardId = null)
    {
        Kind = kind;
        CardId = cardId;
    }

    public CardFilterKind Kind { get; }
    public Guid? CardId { get; }

    public string Label
    {
        get => _label;
        set => Set(ref _label, value);
    }

    public override string ToString() => Label;
}

public sealed class FilterOption : ObservableObject
{
    private string _label = "";

    public FilterOption(SubscriptionFilter value) => Value = value;

    public SubscriptionFilter Value { get; }

    public string Label
    {
        get => _label;
        set => Set(ref _label, value);
    }

    public override string ToString() => Label;
}

/// <summary>Opción del selector de idioma (bandera).</summary>
public sealed record LanguageOption(string Code, string Name, string FlagCode, bool IsSelected, bool IsAuto);

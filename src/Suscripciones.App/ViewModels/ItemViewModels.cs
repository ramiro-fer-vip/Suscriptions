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

    public static string CycleSuffix(Subscription s) => s.Cycle switch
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
    public bool HasPlan => !string.IsNullOrWhiteSpace(Model.PlanName);
    public string Subtitle { get; private set; } = "";
    public string PriceText { get; private set; } = "";
    public string CycleText { get; private set; } = "";
    public string DueText { get; private set; } = "";
    public string DaysLeftText { get; private set; } = "";
    public Urgency Urgency { get; private set; }
    public string RenewalText { get; private set; } = "";
    public bool IsAutomatic => Model.Renewal == RenewalMode.Automatic;
    public string ToggleRenewalTooltip => Loc.T(IsAutomatic ? "Tip_StopRenewal" : "Tip_ResumeRenewal");
    public string CardText { get; private set; } = "";
    public bool HasCard { get; private set; }
    public string AlertText { get; private set; } = "";
    public string BenefitsText { get; private set; } = "";
    public bool HasBenefits => Model.Benefits.Count > 0;
    public IReadOnlyList<string> BenefitChips { get; private set; } = Array.Empty<string>();
    public string DetailsTooltip { get; private set; } = "";
    public bool HasDetails => DetailsTooltip.Length > 0;
    public bool IsExpired { get; private set; }

    public void Refresh()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var state = Model.GetState(today);
        IsExpired = state == SubscriptionState.Expired;
        var days = Model.NextDueDate.DayNumber - today.DayNumber;

        Image = ImageLoader.Load(_store.GetImagePath(Model.ImageFile));

        PlanText = Model.PlanName.Trim();
        var parts = new List<string> { BillingCalendar.Describe(Model) };
        if (!string.IsNullOrWhiteSpace(Model.SubscribedVia)) parts.Add(Loc.T("Sub_ViaFmt", Model.SubscribedVia.Trim()));
        Subtitle = string.Join(" · ", parts);

        PriceText = Model.Price > 0 ? Format.Money(Model.Price, Model.Currency) : Loc.T("Price_None");
        CycleText = Model.Price > 0 ? Format.CycleSuffix(Model) : "";

        DueText = Loc.T(state == SubscriptionState.Expired ? "Due_Ended" : IsAutomatic ? "Due_Expires" : "Due_Ends",
            Format.Date(Model.NextDueDate));

        DaysLeftText = state switch
        {
            SubscriptionState.Expired => days == -1 ? Loc.T("Days_ExpiredYesterday") : Loc.T("Days_ExpiredAgo", -days),
            _ when days == 0 => Loc.T(IsAutomatic ? "Days_ExpiresToday" : "Days_EndsToday"),
            _ when days == 1 => Loc.T(IsAutomatic ? "Days_ExpiresTomorrow" : "Days_EndsTomorrow"),
            _ => Loc.T(IsAutomatic ? "Days_InDays" : "Days_EndsInDays", days)
        };

        var offsets = AlertEngine.GetEffectiveOffsets(Model, _data.Settings);
        var soonThreshold = offsets.Count > 0 ? Math.Max(offsets.Max(), 1) : 7;
        Urgency = state == SubscriptionState.Expired ? Urgency.Expired
            : days <= 0 ? Urgency.Today
            : days <= soonThreshold ? Urgency.Soon
            : Urgency.Normal;

        RenewalText = state switch
        {
            SubscriptionState.Active => Loc.T("Renewal_Auto"),
            SubscriptionState.Ending => Loc.T("Renewal_Stopped"),
            _ => Loc.T("Renewal_Finished")
        };

        var card = _data.Cards.FirstOrDefault(c => c.Id == Model.CardId);
        HasCard = card is not null;
        CardText = card is null ? "" : $"{card.Brand} •••• {card.Last4}" + (string.IsNullOrWhiteSpace(card.Bank) ? "" : $" · {card.Bank}");

        AlertText = AlertEngine.Describe(Model, _data.Settings);
        BenefitChips = Model.Benefits.Select(Format.Benefit).ToList();
        BenefitsText = string.Join(" · ", BenefitChips);

        var tip = new List<string>();
        if (!string.IsNullOrWhiteSpace(Model.PlanFeatures)) tip.Add(Loc.T("Tip_PlanFeatures", Model.PlanFeatures.Trim()));
        if (Model.StartDate is { } start) tip.Add(Loc.T("Tip_StartedOn", Format.Date(start)));
        if (!string.IsNullOrWhiteSpace(Model.Notes)) tip.Add(Loc.T("Tip_Notes", Model.Notes.Trim()));
        DetailsTooltip = string.Join("\n\n", tip);

        Raise(string.Empty);
    }
}

/// <summary>Presentación de una tarjeta.</summary>
public sealed class CardItemViewModel : ObservableObject
{
    public CardItemViewModel(PaymentCard model, AppData data)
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
    }

    public PaymentCard Model { get; }
    public string Title { get; }
    public string Initial { get; }
    public string Subtitle { get; }
    public string ExpiryText { get; }
    public string StatusText { get; }
    public Urgency Urgency { get; }
    public string UsageText { get; }
    public string AlertText { get; }
}

/// <summary>Fila de "próximos vencimientos" (suscripciones y tarjetas).</summary>
public sealed record UpcomingItem(string Title, string Detail, string DateText, string DaysText, Urgency Urgency, bool IsCard, DateOnly Date);

/// <summary>Entrada del historial de avisos.</summary>
public sealed class AlertLogItem
{
    public AlertLogItem(AlertLogEntry entry)
    {
        Title = entry.Title;
        Message = entry.Message;
        IsCard = entry.IsCard;
        TimeText = entry.Time.ToString("g", Loc.Culture);
    }

    public string Title { get; }
    public string Message { get; }
    public bool IsCard { get; }
    public string TimeText { get; }
}

/// <summary>Entrada del selector de idioma (bandera + nombre nativo). <c>FlagCode</c> es el idioma cuya bandera se dibuja.</summary>
public sealed record LanguageOption(string Code, string Name, string FlagCode, bool IsSelected, bool IsAuto);

/// <summary>Opción del filtro de la lista; el texto cambia con el idioma sin cambiar de instancia.</summary>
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

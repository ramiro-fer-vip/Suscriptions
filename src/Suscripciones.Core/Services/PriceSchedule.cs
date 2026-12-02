using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;

namespace Suscripciones.Core.Services;

/// <summary>Resultado del precio efectivo de un cobro.</summary>
public readonly record struct PeriodPrice(
    decimal Amount,
    bool Skipped,
    bool Free,
    decimal? PercentOff,
    decimal? RegularAmount = null);

/// <summary>Promoción vigente en una fecha concreta.</summary>
public readonly record struct ActivePromo(PriceRule Rule, DateOnly Start, DateOnly EndExclusive);

/// <summary>Cálculo de promociones por calendario y precio efectivo.</summary>
public static class PriceSchedule
{
    public static int PeriodNumber(Subscription s, DateOnly due)
    {
        if (!s.HasSchedule) return 1;
        var interval = BillingCalendar.GetInterval(s);
        for (var n = 0; n <= 2400; n++)
        {
            if (BillingCalendar.AddPeriods(s.AnchorDate, interval, n) == due)
                return n == 0 ? 1 : n;
        }

        var days = Math.Max(0, due.DayNumber - s.AnchorDate.DayNumber);
        var approx = BillingCalendar.GetInterval(s);
        var everyDays = Math.Max(1d, approx.Every) * (approx.Unit switch
        {
            IntervalUnit.Day => 1d,
            IntervalUnit.Week => 7d,
            IntervalUnit.Month => 30.4375,
            _ => 365.25
        });
        return Math.Max(1, (int)Math.Round(days / everyDays));
    }

    public static DateOnly ResolveStart(Subscription s, PriceRule rule) =>
        rule.StartDate ?? s.StartDate ?? s.AnchorDate;

    /// <summary>Primer día en el que ya no aplica la promoción (fin exclusivo).</summary>
    public static DateOnly EndExclusive(Subscription s, PriceRule rule)
    {
        if (rule.Kind == PriceRuleKind.FreeTime && rule.PayFromDate is { } payFrom)
            return payFrom;

        var start = ResolveStart(s, rule);
        if (rule.Kind == PriceRuleKind.FreeTime && rule.FreePhase == FreeTimePhase.AfterFirstPayment)
        {
            // Tras el primer cobro: el gratis dura Duration desde la fecha de inicio (primer pago).
            var every = Math.Max(1, rule.DurationValue);
            return BillingCalendar.AddPeriods(start, new BillingInterval(every, rule.DurationUnit), 1);
        }

        var duration = Math.Max(1, rule.DurationValue);
        return BillingCalendar.AddPeriods(start, new BillingInterval(duration, rule.DurationUnit), 1);
    }

    /// <summary>Fecha desde la que se cobra la tarifa normal tras tiempo gratis.</summary>
    public static DateOnly? PayFromDate(Subscription s, PriceRule rule)
    {
        if (rule.Kind != PriceRuleKind.FreeTime) return null;
        return EndExclusive(s, rule);
    }

    public static bool IsActive(Subscription s, PriceRule rule, DateOnly day)
    {
        if (rule.Kind is PriceRuleKind.SkipPeriod or PriceRuleKind.FreePeriods)
            return false;

        var start = ResolveStart(s, rule);
        var end = EndExclusive(s, rule);
        if (rule.Kind == PriceRuleKind.FreeTime && rule.FreePhase == FreeTimePhase.AfterFirstPayment)
        {
            // Activa como “hay promo de tiempo gratis” desde el inicio hasta el fin del tramo gratis
            // (incluye el día del primer pago, aunque ese día se cobre).
            return day >= start && day < end;
        }

        return day >= start && day < end;
    }

    /// <summary>true si en <paramref name="due"/> el cobro es gratis por la regla.</summary>
    public static bool IsFreeDue(Subscription s, PriceRule rule, DateOnly due)
    {
        if (rule.Kind != PriceRuleKind.FreeTime) return false;
        var start = ResolveStart(s, rule);
        var end = EndExclusive(s, rule);
        if (rule.FreePhase == FreeTimePhase.AfterFirstPayment)
            return due > start && due < end; // el primer cobro (start) se paga
        return due >= start && due < end;
    }

    public static IEnumerable<ActivePromo> ActivePromos(Subscription s, DateOnly day)
    {
        foreach (var rule in s.PriceRules)
        {
            if (!IsActive(s, rule, day)) continue;
            yield return new ActivePromo(rule, ResolveStart(s, rule), EndExclusive(s, rule));
        }
    }

    public static bool HasActivePromo(Subscription s, DateOnly day) =>
        ActivePromos(s, day).Any();

    /// <summary>Precio normal/final (sin descuento activo), según la base del precio guardado.</summary>
    public static decimal RegularAmount(Subscription s)
    {
        var discount = s.PriceRules
            .Where(r => r.Kind == PriceRuleKind.DiscountPercent)
            .OrderByDescending(r => r.StartDate ?? DateOnly.MinValue)
            .FirstOrDefault();
        if (discount is null) return Math.Max(0, s.Price);

        var pct = Math.Clamp(discount.PercentOff, 0, 100);
        if (discount.PriceBasis == PriceAmountBasis.Current && pct is > 0 and < 100)
            return Math.Round(s.Price * 100m / (100m - pct), 2, MidpointRounding.AwayFromZero);
        return Math.Max(0, s.Price);
    }

    /// <summary>Plan efectivo: mejora promocional si aplica; si no, plan posterior o el de la suscripción.</summary>
    public static string EffectivePlanName(Subscription s, DateOnly day)
    {
        foreach (var p in ActivePromos(s, day))
        {
            if (p.Rule.Kind == PriceRuleKind.PlanUpgrade && !string.IsNullOrWhiteSpace(p.Rule.UpgradePlanName))
                return p.Rule.UpgradePlanName.Trim();
        }

        foreach (var r in s.PriceRules.Where(x => x.Kind == PriceRuleKind.PlanUpgrade))
        {
            if (!string.IsNullOrWhiteSpace(r.AfterPlanName))
                return r.AfterPlanName.Trim();
        }

        return s.PlanName?.Trim() ?? "";
    }

    /// <summary>Plan que quedará al terminar la mejora (si hay regla de upgrade).</summary>
    public static string AfterPromoPlanName(Subscription s)
    {
        foreach (var r in s.PriceRules.Where(x => x.Kind == PriceRuleKind.PlanUpgrade))
        {
            if (!string.IsNullOrWhiteSpace(r.AfterPlanName))
                return r.AfterPlanName.Trim();
        }
        return s.PlanName?.Trim() ?? "";
    }

    public static DateOnly? NextPromoEnd(Subscription s, DateOnly day)
    {
        DateOnly? best = null;
        foreach (var p in ActivePromos(s, day))
        {
            if (best is null || p.EndExclusive < best) best = p.EndExclusive;
        }
        return best;
    }

    public static PeriodPrice ForPeriod(Subscription s, int period)
    {
        if (!s.HasSchedule)
            return ForDue(s, s.AnchorDate);

        var interval = BillingCalendar.GetInterval(s);
        var due = BillingCalendar.AddPeriods(s.AnchorDate, interval, Math.Max(0, period - 1));
        return ForDue(s, due);
    }

    public static PeriodPrice ForDue(Subscription s, DateOnly due)
    {
        var regular = RegularAmount(s);

        if (s.Kind is SubscriptionKind.Lifetime or SubscriptionKind.Undefined)
            return new(Math.Max(0, s.Price), false, s.Kind == SubscriptionKind.Undefined && s.Price <= 0, null, regular);

        if (s.Kind == SubscriptionKind.Free && s.PriceRules.Count == 0)
            return new(0, false, true, null, 0);

        foreach (var p in ActivePromos(s, due).OrderBy(x => x.Start).ThenBy(x => x.Rule.Kind))
        {
            switch (p.Rule.Kind)
            {
                case PriceRuleKind.FreeTime when IsFreeDue(s, p.Rule, due):
                    return new(0, false, true, null, regular);
                case PriceRuleKind.DiscountPercent:
                    var pct = Math.Clamp(p.Rule.PercentOff, 0, 100);
                    if (p.Rule.PriceBasis == PriceAmountBasis.Current)
                        return new(Math.Max(0, s.Price), false, false, pct, regular);
                    var amount = Math.Round(regular * (100 - pct) / 100m, 2, MidpointRounding.AwayFromZero);
                    return new(amount, false, false, pct, regular);
            }
        }

        if (s.Kind == SubscriptionKind.Free && s.Price <= 0)
            return new(0, false, true, null, 0);

        return new(regular, false, false, null, regular);
    }

    public static IReadOnlyList<string> DescribeRules(Subscription s, DateOnly? asOf = null)
    {
        var today = asOf ?? DateOnly.FromDateTime(DateTime.Today);
        var list = new List<string>();
        foreach (var r in s.PriceRules.OrderBy(x => ResolveStart(s, x)).ThenBy(x => x.Kind))
        {
            if (r.Kind is PriceRuleKind.SkipPeriod or PriceRuleKind.FreePeriods) continue;
            var end = EndExclusive(s, r);
            if (end <= today) continue;
            list.Add(DescribeRule(s, r) + " · " + Loc.T("Promo_Until", end.ToString("d", Loc.Culture)));
        }
        return list;
    }

    public static string DescribeRule(Subscription s, PriceRule r)
    {
        var unit = DurationUnitLabel(r.DurationUnit);
        var dur = Math.Max(1, r.DurationValue);
        return r.Kind switch
        {
            PriceRuleKind.DiscountPercent =>
                Loc.T(r.PriceBasis == PriceAmountBasis.Current ? "Promo_DiscountCurrent" : "Promo_DiscountRegular",
                    r.PercentOff, dur, unit),
            PriceRuleKind.FreeTime when r.PayFromDate is { } pay =>
                Loc.T("Promo_FreeUntil", pay.ToString("d", Loc.Culture)),
            PriceRuleKind.FreeTime when r.FreePhase == FreeTimePhase.AfterFirstPayment =>
                Loc.T("Promo_FreeAfterFirst", dur, unit),
            PriceRuleKind.FreeTime => Loc.T("Promo_FreeTime", dur, unit),
            PriceRuleKind.PlanUpgrade => Loc.T("Promo_PlanUpgrade",
                string.IsNullOrWhiteSpace(r.UpgradePlanName) ? "—" : r.UpgradePlanName.Trim(),
                string.IsNullOrWhiteSpace(r.AfterPlanName)
                    ? (string.IsNullOrWhiteSpace(s.PlanName) ? "—" : s.PlanName.Trim())
                    : r.AfterPlanName.Trim(),
                dur, unit),
            _ => r.Kind.ToString()
        };
    }

    /// <summary>Texto de precio actual vs final para tooltips / Atención / avisos.</summary>
    public static string? PromoPriceSummary(Subscription s, DateOnly today)
    {
        var active = ActivePromos(s, today).OrderBy(x => x.EndExclusive).ToList();
        if (active.Count == 0) return null;

        var parts = new List<string>();
        foreach (var p in active)
        {
            var periodNow = ForDue(s, s.NextDueDate >= today ? s.NextDueDate : today);
            var regular = RegularAmount(s);
            switch (p.Rule.Kind)
            {
                case PriceRuleKind.DiscountPercent:
                    parts.Add(Loc.T("Promo_PriceThen",
                        FormatAmount(periodNow.Amount, s.Currency),
                        FormatAmount(regular, s.Currency),
                        p.EndExclusive.ToString("d", Loc.Culture)));
                    break;
                case PriceRuleKind.FreeTime:
                    var payFrom = PayFromDate(s, p.Rule) ?? p.EndExclusive;
                    parts.Add(Loc.T("Promo_FreeThenPay",
                        FormatAmount(regular, s.Currency),
                        payFrom.ToString("d", Loc.Culture)));
                    break;
                case PriceRuleKind.PlanUpgrade:
                    var after = string.IsNullOrWhiteSpace(p.Rule.AfterPlanName) ? s.PlanName : p.Rule.AfterPlanName;
                    parts.Add(Loc.T("Promo_PlanThen",
                        p.Rule.UpgradePlanName.Trim(),
                        string.IsNullOrWhiteSpace(after) ? "—" : after.Trim(),
                        p.EndExclusive.ToString("d", Loc.Culture)));
                    break;
            }
        }

        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    public static string? AttentionPromoDetail(Subscription s, DateOnly today)
    {
        var summary = PromoPriceSummary(s, today);
        if (summary is null) return null;
        var active = ActivePromos(s, today).OrderBy(x => x.EndExclusive).Select(p => DescribeRule(s, p.Rule));
        return Loc.T("Att_PromoActive", string.Join(" · ", active)) + " · " + summary;
    }

    public static string DurationUnitLabel(IntervalUnit unit) => unit switch
    {
        IntervalUnit.Day => Loc.T("Unit_Days"),
        IntervalUnit.Week => Loc.T("Unit_Weeks"),
        IntervalUnit.Month => Loc.T("Unit_Months"),
        _ => Loc.T("Unit_Years")
    };

    private static string FormatAmount(decimal amount, string currency) =>
        $"{amount.ToString("0.##", Loc.Culture)} {currency}".Trim();

    public static void MigrateLegacyRules(Subscription s)
    {
        var interval = BillingCalendar.GetInterval(s);
        foreach (var r in s.PriceRules)
        {
            r.UpgradePlanName ??= "";
            r.AfterPlanName ??= "";

            if (r.Kind is PriceRuleKind.FreeTime or PriceRuleKind.PlanUpgrade
                || (r.Kind == PriceRuleKind.DiscountPercent && r.StartDate is not null))
            {
                if (r.DurationValue < 1) r.DurationValue = Math.Max(1, r.PeriodCount);
                r.StartDate ??= s.StartDate ?? s.AnchorDate;
                continue;
            }

            var startPeriod = Math.Max(1, r.StartPeriod);
            var count = r.Kind == PriceRuleKind.SkipPeriod ? 1 : Math.Max(1, r.PeriodCount);
            r.StartDate = BillingCalendar.AddPeriods(s.AnchorDate, interval, Math.Max(0, startPeriod - 1));
            r.DurationValue = Math.Max(1, count * Math.Max(1, interval.Every));
            r.DurationUnit = interval.Unit;

            if (r.Kind is PriceRuleKind.SkipPeriod or PriceRuleKind.FreePeriods)
                r.Kind = PriceRuleKind.FreeTime;

            r.StartPeriod = 1;
            r.PeriodCount = 1;
        }
    }
}

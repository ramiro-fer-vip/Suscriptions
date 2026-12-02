using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;

namespace Suscripciones.Core.Services;

/// <summary>Resultado del precio efectivo de un cobro.</summary>
public readonly record struct PeriodPrice(decimal Amount, bool Skipped, bool Free, decimal? PercentOff);

/// <summary>Promoción vigente en una fecha concreta.</summary>
public readonly record struct ActivePromo(PriceRule Rule, DateOnly Start, DateOnly EndExclusive);

/// <summary>Cálculo de promociones por calendario y precio efectivo.</summary>
public static class PriceSchedule
{
    /// <summary>
    /// Número de periodo (1 = primer cobro) que corresponde a la fecha de pago/renovación indicada.
    /// Se cuenta desde el ancla: el periodo n cae en AddPeriods(ancla, n).
    /// </summary>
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
        var start = ResolveStart(s, rule);
        var every = Math.Max(1, rule.DurationValue);
        return BillingCalendar.AddPeriods(start, new BillingInterval(every, rule.DurationUnit), 1);
    }

    public static bool IsActive(Subscription s, PriceRule rule, DateOnly day)
    {
        if (rule.Kind is PriceRuleKind.SkipPeriod or PriceRuleKind.FreePeriods)
            return false; // deben haberse migrado; si quedan, se ignoran aquí

        var start = ResolveStart(s, rule);
        var end = EndExclusive(s, rule);
        return day >= start && day < end;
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

    /// <summary>Plan efectivo hoy: el de la mejora promocional si aplica; si no, el plan normal.</summary>
    public static string EffectivePlanName(Subscription s, DateOnly day)
    {
        foreach (var p in ActivePromos(s, day))
        {
            if (p.Rule.Kind == PriceRuleKind.PlanUpgrade && !string.IsNullOrWhiteSpace(p.Rule.UpgradePlanName))
                return p.Rule.UpgradePlanName.Trim();
        }
        return s.PlanName?.Trim() ?? "";
    }

    /// <summary>Próximo fin de promoción activa (el más cercano), o null.</summary>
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
        // Sin fecha concreta: periodo 1 = ancla, 2 = un ciclo después, etc.
        if (!s.HasSchedule)
            return ForDue(s, s.AnchorDate);

        var interval = BillingCalendar.GetInterval(s);
        var due = BillingCalendar.AddPeriods(s.AnchorDate, interval, Math.Max(0, period - 1));
        return ForDue(s, due);
    }

    public static PeriodPrice ForDue(Subscription s, DateOnly due)
    {
        if (s.Kind is SubscriptionKind.Lifetime or SubscriptionKind.Undefined)
            return new(Math.Max(0, s.Price), false, s.Kind == SubscriptionKind.Undefined && s.Price <= 0, null);

        if (s.Kind == SubscriptionKind.Free && s.PriceRules.Count == 0)
            return new(0, false, true, null);

        foreach (var p in ActivePromos(s, due).OrderBy(x => x.Start).ThenBy(x => x.Rule.Kind))
        {
            switch (p.Rule.Kind)
            {
                case PriceRuleKind.FreeTime:
                    return new(0, false, true, null);
                case PriceRuleKind.DiscountPercent:
                    var pct = Math.Clamp(p.Rule.PercentOff, 0, 100);
                    var amount = Math.Round(s.Price * (100 - pct) / 100m, 2, MidpointRounding.AwayFromZero);
                    return new(amount, false, false, pct);
            }
        }

        if (s.Kind == SubscriptionKind.Free && s.Price <= 0)
            return new(0, false, true, null);

        return new(Math.Max(0, s.Price), false, false, null);
    }

    /// <summary>Texto corto de las promociones (chips). Solo las vigentes o futuras.</summary>
    public static IReadOnlyList<string> DescribeRules(Subscription s, DateOnly? asOf = null)
    {
        var today = asOf ?? DateOnly.FromDateTime(DateTime.Today);
        var list = new List<string>();
        foreach (var r in s.PriceRules.OrderBy(x => ResolveStart(s, x)).ThenBy(x => x.Kind))
        {
            if (r.Kind is PriceRuleKind.SkipPeriod or PriceRuleKind.FreePeriods) continue;
            var end = EndExclusive(s, r);
            if (end <= today) continue; // ya terminó: la tarifa/plan normal ya aplican
            list.Add(DescribeRule(r) + " · " + Loc.T("Promo_Until", end.ToString("d", Loc.Culture)));
        }
        return list;
    }

    public static string DescribeRule(PriceRule r)
    {
        var unit = DurationUnitLabel(r.DurationUnit);
        var dur = Math.Max(1, r.DurationValue);
        return r.Kind switch
        {
            PriceRuleKind.DiscountPercent => Loc.T("Promo_Discount", r.PercentOff, dur, unit),
            PriceRuleKind.FreeTime => Loc.T("Promo_FreeTime", dur, unit),
            PriceRuleKind.PlanUpgrade => Loc.T("Promo_PlanUpgrade",
                string.IsNullOrWhiteSpace(r.UpgradePlanName) ? "—" : r.UpgradePlanName.Trim(), dur, unit),
            _ => r.Kind.ToString()
        };
    }

    /// <summary>Detalle para Atención: promoción activa y cuándo vuelve lo normal.</summary>
    public static string? AttentionPromoDetail(Subscription s, DateOnly today)
    {
        var active = ActivePromos(s, today).OrderBy(x => x.EndExclusive).ToList();
        if (active.Count == 0) return null;

        var parts = active.Select(p => DescribeRule(p.Rule)).ToList();
        var end = active[0].EndExclusive;
        return Loc.T("Att_PromoActive", string.Join(" · ", parts))
               + " · "
               + Loc.T("Att_PromoReverts", end.ToString("d", Loc.Culture));
    }

    public static string DurationUnitLabel(IntervalUnit unit) => unit switch
    {
        IntervalUnit.Day => Loc.T("Unit_Days"),
        IntervalUnit.Week => Loc.T("Unit_Weeks"),
        IntervalUnit.Month => Loc.T("Unit_Months"),
        _ => Loc.T("Unit_Years")
    };

    /// <summary>Convierte reglas antiguas (periodos de cobro / Skip) al modelo por duración.</summary>
    public static void MigrateLegacyRules(Subscription s)
    {
        var interval = BillingCalendar.GetInterval(s);
        foreach (var r in s.PriceRules)
        {
            r.UpgradePlanName ??= "";

            if (r.Kind is PriceRuleKind.FreeTime or PriceRuleKind.PlanUpgrade
                || (r.Kind == PriceRuleKind.DiscountPercent && r.StartDate is not null))
            {
                if (r.DurationValue < 1) r.DurationValue = Math.Max(1, r.PeriodCount);
                r.StartDate ??= s.StartDate ?? s.AnchorDate;
                continue;
            }

            // Descuento / FreePeriods / SkipPeriod basados en periodos de cobro.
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

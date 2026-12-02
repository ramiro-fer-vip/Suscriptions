using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;

namespace Suscripciones.Core.Services;

/// <summary>Resultado del precio efectivo de un periodo de cobro.</summary>
public readonly record struct PeriodPrice(decimal Amount, bool Skipped, bool Free, decimal? PercentOff);

/// <summary>Cálculo de promociones, periodos gratis y saltos de cobro.</summary>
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
        // Ancla = contratación → el 1.er cobro suele ser n=1; si el ancla es el propio cobro, n=0 cuenta como periodo 1.
        for (var n = 0; n <= 2400; n++)
        {
            if (BillingCalendar.AddPeriods(s.AnchorDate, interval, n) == due)
                return n == 0 ? 1 : n;
        }

        // Si no coincide exactamente (p. ej. ancla distinta), estima por días.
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

    public static PeriodPrice ForPeriod(Subscription s, int period)
    {
        period = Math.Max(1, period);

        if (s.Kind is SubscriptionKind.Lifetime or SubscriptionKind.Undefined)
            return new(Math.Max(0, s.Price), false, s.Kind == SubscriptionKind.Undefined && s.Price <= 0, null);

        if (s.Kind == SubscriptionKind.Free && (s.PriceRules.Count == 0 || OnlyLifetimeLike(s)))
            return new(0, false, true, null);

        foreach (var rule in s.PriceRules)
        {
            switch (rule.Kind)
            {
                case PriceRuleKind.SkipPeriod when rule.StartPeriod == period:
                    return new(0, true, false, null);
                case PriceRuleKind.FreePeriods when InRange(period, rule.StartPeriod, rule.PeriodCount):
                    return new(0, false, true, null);
                case PriceRuleKind.DiscountPercent when InRange(period, rule.StartPeriod, rule.PeriodCount):
                    var pct = Math.Clamp(rule.PercentOff, 0, 100);
                    var amount = Math.Round(s.Price * (100 - pct) / 100m, 2, MidpointRounding.AwayFromZero);
                    return new(amount, false, false, pct);
            }
        }

        if (s.Kind == SubscriptionKind.Free && s.Price <= 0)
            return new(0, false, true, null);

        return new(Math.Max(0, s.Price), false, false, null);
    }

    public static PeriodPrice ForDue(Subscription s, DateOnly due) =>
        ForPeriod(s, PeriodNumber(s, due));

    /// <summary>Texto corto de las promociones configuradas (para chips y tooltips).</summary>
    public static IReadOnlyList<string> DescribeRules(Subscription s)
    {
        var list = new List<string>();
        foreach (var r in s.PriceRules.OrderBy(x => x.StartPeriod).ThenBy(x => x.Kind))
        {
            list.Add(r.Kind switch
            {
                PriceRuleKind.DiscountPercent => Loc.T("Promo_Discount", r.PercentOff, r.PeriodCount, r.StartPeriod),
                PriceRuleKind.SkipPeriod => Loc.T("Promo_Skip", r.StartPeriod),
                PriceRuleKind.FreePeriods => Loc.T("Promo_Free", r.PeriodCount),
                _ => r.Kind.ToString()
            });
        }
        return list;
    }

    private static bool InRange(int period, int start, int count)
    {
        start = Math.Max(1, start);
        count = Math.Max(1, count);
        return period >= start && period < start + count;
    }

    private static bool OnlyLifetimeLike(Subscription s) =>
        s.Kind == SubscriptionKind.Lifetime;
}

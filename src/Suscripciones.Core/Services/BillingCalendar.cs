using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;

namespace Suscripciones.Core.Services;

/// <summary>Periodicidad normalizada: "cada N unidades".</summary>
public readonly record struct BillingInterval(int Every, IntervalUnit Unit);

/// <summary>Cálculo de fechas de vencimiento (mensual, anual, semanal, personalizado...).</summary>
public static class BillingCalendar
{
    public static BillingInterval GetInterval(Subscription s) =>
        GetInterval(s.Cycle, s.CustomEvery, s.CustomUnit);

    public static BillingInterval GetInterval(BillingCycle cycle, int customEvery = 1, IntervalUnit customUnit = IntervalUnit.Month) =>
        cycle switch
        {
            BillingCycle.Weekly => new(1, IntervalUnit.Week),
            BillingCycle.Biweekly => new(2, IntervalUnit.Week),
            BillingCycle.Monthly => new(1, IntervalUnit.Month),
            BillingCycle.Bimonthly => new(2, IntervalUnit.Month),
            BillingCycle.Quarterly => new(3, IntervalUnit.Month),
            BillingCycle.Semiannual => new(6, IntervalUnit.Month),
            BillingCycle.Annual => new(1, IntervalUnit.Year),
            _ => new(Math.Max(1, customEvery), customUnit)
        };

    /// <summary>
    /// Ocurrencia número <paramref name="n"/> a partir de la fecha ancla. Se calcula siempre desde el ancla
    /// (no encadenando) para que el día 31 no se "desplace" al 28 de forma permanente.
    /// </summary>
    public static DateOnly AddPeriods(DateOnly anchor, BillingInterval interval, int n)
    {
        var total = (long)Math.Max(1, interval.Every) * n;
        return interval.Unit switch
        {
            IntervalUnit.Day => anchor.AddDays(checked((int)total)),
            IntervalUnit.Week => anchor.AddDays(checked((int)(total * 7))),
            IntervalUnit.Month => anchor.AddMonths(checked((int)total)),
            IntervalUnit.Year => anchor.AddYears(checked((int)total)),
            _ => throw new ArgumentOutOfRangeException(nameof(interval))
        };
    }

    /// <summary>Primera ocurrencia (desde el ancla) que sea igual o posterior a <paramref name="reference"/>.</summary>
    public static DateOnly NextOnOrAfter(DateOnly anchor, BillingInterval interval, DateOnly reference)
    {
        if (anchor >= reference) return anchor;

        var days = reference.DayNumber - anchor.DayNumber;
        var n = (int)Math.Max(0, Math.Floor(days / ApproxDays(interval)) - 1);
        while (AddPeriods(anchor, interval, n) < reference) n++;
        return AddPeriods(anchor, interval, n);
    }

    /// <summary>Siguiente vencimiento estrictamente posterior a <paramref name="current"/>.</summary>
    public static DateOnly NextAfter(DateOnly anchor, BillingInterval interval, DateOnly current) =>
        NextOnOrAfter(anchor, interval, current.AddDays(1));

    private static double ApproxDays(BillingInterval i) => Math.Max(1, i.Every) * i.Unit switch
    {
        IntervalUnit.Day => 1d,
        IntervalUnit.Week => 7d,
        IntervalUnit.Month => 30.4375,
        _ => 365.25
    };

    /// <summary>Equivalente mensual de un importe cobrado en el intervalo indicado.</summary>
    public static decimal ToMonthly(decimal amount, BillingInterval interval) =>
        amount * 30.4375m / (decimal)ApproxDays(interval);

    public static string Describe(Subscription s)
    {
        if (s.Kind == SubscriptionKind.Lifetime || !s.HasSchedule)
            return Loc.T("Cycle_Lifetime");
        if (s.Kind == SubscriptionKind.Free && s.Price <= 0 && s.PriceRules.Count == 0)
            return Loc.T("Cycle_Free");

        return s.Cycle switch
        {
            BillingCycle.Weekly => Loc.T("Cycle_Weekly"),
            BillingCycle.Biweekly => Loc.T("Cycle_Biweekly"),
            BillingCycle.Monthly => Loc.T("Cycle_Monthly"),
            BillingCycle.Bimonthly => Loc.T("Cycle_Bimonthly"),
            BillingCycle.Quarterly => Loc.T("Cycle_Quarterly"),
            BillingCycle.Semiannual => Loc.T("Cycle_Semiannual"),
            BillingCycle.Annual => Loc.T("Cycle_Annual"),
            _ => DescribeCustom(s.CustomEvery, s.CustomUnit)
        };
    }

    private static string DescribeCustom(int every, IntervalUnit unit)
    {
        every = Math.Max(1, every);
        if (every == 1)
        {
            return unit switch
            {
                IntervalUnit.Day => Loc.T("Cycle_EveryDay"),
                IntervalUnit.Week => Loc.T("Cycle_EveryWeek"),
                IntervalUnit.Month => Loc.T("Cycle_EveryMonth"),
                _ => Loc.T("Cycle_EveryYear")
            };
        }

        var plural = unit switch
        {
            IntervalUnit.Day => Loc.T("Unit_Days"),
            IntervalUnit.Week => Loc.T("Unit_Weeks"),
            IntervalUnit.Month => Loc.T("Unit_Months"),
            _ => Loc.T("Unit_Years")
        };
        return Loc.T("Cycle_EveryN", every, plural);
    }
}
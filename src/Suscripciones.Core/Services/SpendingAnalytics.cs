using Suscripciones.Core.Models;

namespace Suscripciones.Core.Services;

/// <summary>Un cobro concreto en una fecha (importe efectivo tras promociones).</summary>
public readonly record struct SpendCharge(
    DateOnly Date,
    decimal Amount,
    string Currency,
    Guid SubscriptionId,
    string ServiceName,
    BillingCycle Cycle,
    string CycleLabel);

/// <summary>Total agrupado por periodicidad y moneda.</summary>
public readonly record struct CycleSpendTotal(string CycleLabel, string Currency, decimal Amount);

/// <summary>Totales por moneda.</summary>
public readonly record struct CurrencyTotal(string Currency, decimal Amount);

/// <summary>Pronóstico de cobros de un mes concreto, separados por periodicidad.</summary>
public sealed class MonthSpendForecast
{
    public required int Year { get; init; }
    public required int Month { get; init; }
    public required IReadOnlyList<CycleSpendTotal> ByCycle { get; init; }
    public required IReadOnlyList<CurrencyTotal> Totals { get; init; }
    public required IReadOnlyList<SpendCharge> Charges { get; init; }
}

/// <summary>Pagos anuales previstos en un mes concreto.</summary>
public sealed class AnnualMonthBucket
{
    public required int Year { get; init; }
    public required int Month { get; init; }
    public required IReadOnlyList<CurrencyTotal> Totals { get; init; }
    public required IReadOnlyList<SpendCharge> Charges { get; init; }
}

/// <summary>Resumen estadístico de gastos (mensual / anual separados).</summary>
public sealed class SpendStats
{
    public required int PreviousYear { get; init; }
    public required int PreviousMonth { get; init; }

    /// <summary>Cobros de ciclo mensual en el mes calendario anterior.</summary>
    public required IReadOnlyList<CurrencyTotal> PreviousMonthMonthly { get; init; }

    /// <summary>Cobros anuales en el mes calendario anterior (si los hubo).</summary>
    public required IReadOnlyList<CurrencyTotal> PreviousMonthAnnual { get; init; }

    /// <summary>Cobros anuales ya realizados en el año calendario actual.</summary>
    public required IReadOnlyList<CurrencyTotal> YearPastAnnual { get; init; }

    /// <summary>Promedio de gasto mensual realizado (meses con cobros), sin Lifetime.</summary>
    public required IReadOnlyList<CurrencyTotal> AveragePastMonth { get; init; }

    /// <summary>Cobros de ciclo mensual del próximo mes calendario.</summary>
    public required IReadOnlyList<CurrencyTotal> NextMonthMonthly { get; init; }

    /// <summary>Pagos anuales futuros (12 meses), agrupados por mes de vencimiento.</summary>
    public required IReadOnlyList<AnnualMonthBucket> UpcomingAnnualByMonth { get; init; }

    /// <summary>Pronóstico mixto del mes siguiente (resumen de la lista principal).</summary>
    public required MonthSpendForecast NextMonth { get; init; }
}

/// <summary>
/// Cálculos de gasto reales por fecha de cobro (no equivalentes mensuales de anuales).
/// Excluye Lifetime. El promedio pasado incluye canceladas aún vigentes y ya caducadas.
/// </summary>
public static class SpendingAnalytics
{
    public static SpendStats Build(AppData data, DateOnly today)
    {
        var thisMonthStart = new DateOnly(today.Year, today.Month, 1);
        var prevMonthStart = thisMonthStart.AddMonths(-1);
        var yearStart = new DateOnly(today.Year, 1, 1);
        var nextMonthStart = thisMonthStart.AddMonths(1);
        var upcomingEnd = today.AddYears(1);

        var prevMonthCharges = AllCharges(data, prevMonthStart, thisMonthStart).ToList();
        var yearPastCharges = AllCharges(data, yearStart, today).ToList();
        var allPast = AllCharges(data, DateOnly.MinValue, today).ToList();
        var nextMonthForecast = ForecastMonth(data, nextMonthStart.Year, nextMonthStart.Month);
        var upcomingAnnual = AllCharges(data, today, upcomingEnd, futureOnlyAutomatic: true)
            .Where(IsAnnualCycle)
            .ToList();

        var annualBuckets = upcomingAnnual
            .GroupBy(c => (c.Date.Year, c.Date.Month))
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
            .Select(g => new AnnualMonthBucket
            {
                Year = g.Key.Year,
                Month = g.Key.Month,
                Totals = SumByCurrency(g),
                Charges = g.OrderBy(c => c.Date).ThenBy(c => c.ServiceName).ToList()
            })
            .ToList();

        return new SpendStats
        {
            PreviousYear = prevMonthStart.Year,
            PreviousMonth = prevMonthStart.Month,
            PreviousMonthMonthly = SumByCurrency(prevMonthCharges.Where(IsMonthlyCycle)),
            PreviousMonthAnnual = SumByCurrency(prevMonthCharges.Where(IsAnnualCycle)),
            YearPastAnnual = SumByCurrency(yearPastCharges.Where(IsAnnualCycle)),
            // Promedio mensual: solo ciclos mensuales (un cobro anual no debe parecer un mes típico).
            AveragePastMonth = AverageByMonth(allPast.Where(IsMonthlyCycle).ToList()),
            NextMonthMonthly = SumByCurrency(nextMonthForecast.Charges.Where(IsMonthlyCycle)),
            UpcomingAnnualByMonth = annualBuckets,
            NextMonth = nextMonthForecast
        };
    }

    public static MonthSpendForecast ForecastMonth(AppData data, int year, int month)
    {
        var from = new DateOnly(year, month, 1);
        var to = from.AddMonths(1);
        var charges = AllCharges(data, from, to, futureOnlyAutomatic: true).ToList();
        var byCycle = charges
            .GroupBy(c => (c.CycleLabel, c.Currency))
            .Select(g => new CycleSpendTotal(g.Key.CycleLabel, g.Key.Currency, g.Sum(x => x.Amount)))
            .OrderBy(t => CycleSortKey(t.CycleLabel))
            .ThenBy(t => t.Currency, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new MonthSpendForecast
        {
            Year = year,
            Month = month,
            ByCycle = byCycle,
            Totals = SumByCurrency(charges),
            Charges = charges
        };
    }

    /// <summary>
    /// Enumera cobros con importe &gt; 0 en [from, to).
    /// Lifetime nunca entra. Canceladas (renovación detenida) solo hasta antes de NextDueDate.
    /// </summary>
    public static IEnumerable<SpendCharge> AllCharges(
        AppData data, DateOnly from, DateOnly toExclusive, bool futureOnlyAutomatic = false)
    {
        foreach (var s in data.Subscriptions)
        {
            if (s.Kind == SubscriptionKind.Lifetime || !s.HasSchedule) continue;
            if (futureOnlyAutomatic && s.Renewal != RenewalMode.Automatic) continue;

            foreach (var charge in ChargesFor(s, from, toExclusive))
                yield return charge;
        }
    }

    public static IEnumerable<SpendCharge> ChargesFor(Subscription s, DateOnly from, DateOnly toExclusive)
    {
        if (s.Kind == SubscriptionKind.Lifetime || !s.HasSchedule) yield break;

        var interval = BillingCalendar.GetInterval(s);
        var label = BillingCalendar.Describe(s);
        var currency = string.IsNullOrWhiteSpace(s.Currency) ? "USD" : s.Currency;

        for (var n = 0; n <= 2400; n++)
        {
            var due = BillingCalendar.AddPeriods(s.AnchorDate, interval, n);
            if (due >= toExclusive) break;
            if (due < from) continue;

            if (s.Renewal == RenewalMode.Stopped && due >= s.NextDueDate) continue;

            var price = PriceSchedule.ForDue(s, due);
            if (price.Amount <= 0 || price.Free || price.Skipped) continue;

            yield return new SpendCharge(
                due, price.Amount, currency, s.Id, s.ServiceName, s.Cycle, label);
        }
    }

    private static bool IsMonthlyCycle(SpendCharge c) => c.Cycle is BillingCycle.Monthly;
    private static bool IsAnnualCycle(SpendCharge c) => c.Cycle is BillingCycle.Annual;

    private static IReadOnlyList<CurrencyTotal> SumByCurrency(IEnumerable<SpendCharge> charges) =>
        charges
            .GroupBy(c => c.Currency, StringComparer.OrdinalIgnoreCase)
            .Select(g => new CurrencyTotal(g.Key, g.Sum(x => x.Amount)))
            .OrderBy(t => t.Currency, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static IReadOnlyList<CurrencyTotal> AverageByMonth(IReadOnlyList<SpendCharge> pastCharges)
    {
        if (pastCharges.Count == 0) return Array.Empty<CurrencyTotal>();

        return pastCharges
            .GroupBy(c => c.Currency, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var months = g
                    .GroupBy(c => (c.Date.Year, c.Date.Month))
                    .Select(m => m.Sum(x => x.Amount))
                    .ToList();
                var avg = months.Sum() / months.Count;
                return new CurrencyTotal(g.Key, Math.Round(avg, 2, MidpointRounding.AwayFromZero));
            })
            .OrderBy(t => t.Currency, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static int CycleSortKey(string label)
    {
        if (label.Contains("week", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("semana", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("settiman", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Woche", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("semaine", StringComparison.OrdinalIgnoreCase))
            return 1;
        if (label.Contains("month", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("mes", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("mese", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Monat", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("mois", StringComparison.OrdinalIgnoreCase))
            return 2;
        if (label.Contains("year", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("año", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("ano", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("ann", StringComparison.OrdinalIgnoreCase) ||
            label.Contains("Jahr", StringComparison.OrdinalIgnoreCase))
            return 4;
        return 3;
    }

    public static string FormatTotals(IEnumerable<CurrencyTotal> totals, Func<decimal, string, string> money) =>
        string.Join(" + ", totals.Select(t => money(t.Amount, t.Currency)));

    public static string FormatCycleBreakdown(IEnumerable<CycleSpendTotal> byCycle, Func<decimal, string, string> money)
    {
        var parts = byCycle
            .Select(t => $"{t.CycleLabel}: {money(t.Amount, t.Currency)}")
            .ToList();
        return string.Join(" · ", parts);
    }
}

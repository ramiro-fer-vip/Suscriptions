using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.Tests;

public class SpendingAnalyticsTests
{
    private static DateOnly Day(int y, int m, int d) => new(y, m, d);

    [Fact]
    public void NextMonth_SeparatesAnnualFromMonthly_WithoutAveraging()
    {
        var nextMonthDue = Day(2026, 4, 10);
        var data = new AppData();
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Netflix", Price = 10, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = nextMonthDue, NextDueDate = nextMonthDue, Renewal = RenewalMode.Automatic
        });
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Adobe", Price = 120, Currency = "USD", Cycle = BillingCycle.Annual,
            AnchorDate = nextMonthDue, NextDueDate = nextMonthDue, Renewal = RenewalMode.Automatic
        });

        var forecast = SpendingAnalytics.ForecastMonth(data, 2026, 4);
        Assert.Equal(130m, Assert.Single(forecast.Totals).Amount);
        Assert.Contains(forecast.ByCycle, t => t.Amount == 10m);
        Assert.Contains(forecast.ByCycle, t => t.Amount == 120m);
    }

    [Fact]
    public void Lifetime_IsExcluded_FromAllSpend()
    {
        var today = Day(2026, 6, 1);
        var data = new AppData();
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "LifetimeApp", Kind = SubscriptionKind.Lifetime, HasSchedule = false, Price = 99, Currency = "USD",
            StartDate = Day(2025, 1, 1)
        });
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Monthly", Price = 5, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = Day(2026, 1, 1), NextDueDate = Day(2026, 7, 1), Renewal = RenewalMode.Automatic
        });

        var past = SpendingAnalytics.AllCharges(data, Day(2026, 1, 1), today).ToList();
        Assert.All(past, c => Assert.Equal("Monthly", c.ServiceName));
        Assert.DoesNotContain(past, c => c.ServiceName == "LifetimeApp");
    }

    [Fact]
    public void AveragePastMonth_IncludesStoppedStillActive_AndExpired()
    {
        var today = Day(2026, 4, 15);
        var data = new AppData();
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Stopped", Price = 30, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = Day(2026, 1, 1), NextDueDate = Day(2026, 5, 1), Renewal = RenewalMode.Stopped
        });
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Expired", Price = 10, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = Day(2026, 1, 1), NextDueDate = Day(2026, 2, 1), Renewal = RenewalMode.Stopped
        });

        var stats = SpendingAnalytics.Build(data, today);
        var avg = Assert.Single(stats.AveragePastMonth);
        Assert.Equal(32.5m, avg.Amount);
    }

    [Fact]
    public void AveragePastMonth_ExcludesAnnualCharges_EvenInOtherCurrency()
    {
        var today = Day(2026, 12, 5);
        var data = new AppData();
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Netflix", Price = 5, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = Day(2026, 1, 1), NextDueDate = Day(2027, 1, 1), Renewal = RenewalMode.Automatic
        });
        // Anual en EUR: no debe aparecer como “promedio mensual” de 49.90 EUR.
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Amazon", Price = 49.90m, Currency = "EUR", Cycle = BillingCycle.Annual,
            AnchorDate = Day(2026, 3, 18), NextDueDate = Day(2027, 3, 18), Renewal = RenewalMode.Automatic
        });

        var stats = SpendingAnalytics.Build(data, today);
        var avg = Assert.Single(stats.AveragePastMonth);
        Assert.Equal("USD", avg.Currency);
        Assert.Equal(5m, avg.Amount);
        Assert.DoesNotContain(stats.AveragePastMonth, t => t.Currency == "EUR");
        Assert.Equal(49.90m, Assert.Single(stats.YearPastAnnual).Amount);
    }

    [Fact]
    public void Build_SeparatesMonthlyAndAnnual_PreviousMonthAndUpcoming()
    {
        var today = Day(2026, 12, 5);
        var data = new AppData();
        // Mensual: cobro el 1 de cada mes
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Netflix", Price = 20, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = Day(2026, 1, 1), NextDueDate = Day(2027, 1, 1), Renewal = RenewalMode.Automatic
        });
        // Anual cobrado en noviembre
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Adobe", Price = 120, Currency = "USD", Cycle = BillingCycle.Annual,
            AnchorDate = Day(2025, 11, 10), NextDueDate = Day(2026, 11, 10), Renewal = RenewalMode.Automatic
        });
        // Anual futuro en marzo 2027 (sin cobro pasado este año)
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "JetBrains", Price = 200, Currency = "USD", Cycle = BillingCycle.Annual,
            AnchorDate = Day(2027, 3, 1), NextDueDate = Day(2027, 3, 1), Renewal = RenewalMode.Automatic
        });

        var stats = SpendingAnalytics.Build(data, today);

        Assert.Equal(2026, stats.PreviousYear);
        Assert.Equal(11, stats.PreviousMonth);
        Assert.Equal(20m, Assert.Single(stats.PreviousMonthMonthly).Amount);
        Assert.Equal(120m, Assert.Single(stats.PreviousMonthAnnual).Amount);
        Assert.Equal(120m, Assert.Single(stats.YearPastAnnual).Amount);
        // Próximo mes = enero 2027: solo el mensual de 20
        Assert.Equal(20m, Assert.Single(stats.NextMonthMonthly).Amount);
        // Adobe próximo cobro nov 2026 ya pasó (hoy 5 dic); JetBrains mar 2027 entra en los 12 meses
        Assert.Contains(stats.UpcomingAnnualByMonth, b => b.Month == 3 && b.Year == 2027);
        Assert.DoesNotContain(stats.UpcomingAnnualByMonth, b => b.Charges.Any(c => c.ServiceName == "Netflix"));
    }

    [Fact]
    public void UpcomingAnnual_DoesNotDuplicateIntoMonthlyBuckets()
    {
        var today = Day(2026, 6, 15);
        var data = new AppData();
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "M", Price = 5, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = Day(2026, 1, 1), NextDueDate = Day(2026, 7, 1), Renewal = RenewalMode.Automatic
        });
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Y", Price = 99, Currency = "USD", Cycle = BillingCycle.Annual,
            AnchorDate = Day(2026, 8, 1), NextDueDate = Day(2026, 8, 1), Renewal = RenewalMode.Automatic
        });

        var stats = SpendingAnalytics.Build(data, today);
        Assert.Empty(stats.PreviousMonthAnnual);
        Assert.Equal(5m, Assert.Single(stats.NextMonthMonthly).Amount);
        var aug = Assert.Single(stats.UpcomingAnnualByMonth);
        Assert.Equal(8, aug.Month);
        Assert.Equal(99m, Assert.Single(aug.Totals).Amount);
    }
}

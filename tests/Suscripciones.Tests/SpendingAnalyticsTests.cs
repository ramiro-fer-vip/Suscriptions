using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.Tests;

public class SpendingAnalyticsTests
{
    private static DateOnly Day(int y, int m, int d) => new(y, m, d);

    [Fact]
    public void NextMonth_SeparatesAnnualFromMonthly_WithoutAveraging()
    {
        var today = Day(2026, 3, 15);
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
        // Cancelada vigente: renovación detenida, fin en el futuro; cobros pasados en ene–mar
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Stopped", Price = 30, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = Day(2026, 1, 1), NextDueDate = Day(2026, 5, 1), Renewal = RenewalMode.Stopped
        });
        // Caducada: fin en febrero
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Expired", Price = 10, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = Day(2026, 1, 1), NextDueDate = Day(2026, 2, 1), Renewal = RenewalMode.Stopped
        });

        var stats = SpendingAnalytics.Build(data, today);
        // Stopped: ene–abr (due < 1 may) = 4×30; Expired: ene (due < 1 feb) = 10
        // Meses: ene=40, feb=30, mar=30, abr=30 → media = 130/4
        var avg = Assert.Single(stats.AveragePastMonth);
        Assert.Equal(32.5m, avg.Amount);
    }

    [Fact]
    public void YearSplit_SeparatesPastAndFuture()
    {
        var today = Day(2026, 6, 15);
        var data = new AppData();
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "M", Price = 10, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = Day(2026, 1, 1), NextDueDate = Day(2026, 7, 1), Renewal = RenewalMode.Automatic
        });

        var stats = SpendingAnalytics.Build(data, today);
        // Past: Jan–May (1,2,3,4,5) if from Jan 1 exclusive today → dues on 1st of each month: Jan..Jun 1?
        // due Jan1,Feb1,Mar1,Apr1,May1,Jun1 — Jun1 < Jun15 so past includes Jun1 → 6×10=60
        Assert.Equal(60m, Assert.Single(stats.YearPast).Amount);
        // Future in 2026: Jul1..Dec1 = 6×10
        Assert.Equal(60m, Assert.Single(stats.YearFuture).Amount);
        Assert.Equal(60m, Assert.Single(stats.MonthlyCycleYearPast).Amount);
    }
}

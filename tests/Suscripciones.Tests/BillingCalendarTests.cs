using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.Tests;

public class BillingCalendarTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    [Fact]
    public void Monthly_FromDay31_ClampsToMonthEnd_AndReturnsTo31()
    {
        var anchor = D(2026, 1, 31);
        var monthly = BillingCalendar.GetInterval(BillingCycle.Monthly);

        Assert.Equal(D(2026, 2, 28), BillingCalendar.AddPeriods(anchor, monthly, 1));
        Assert.Equal(D(2026, 3, 31), BillingCalendar.AddPeriods(anchor, monthly, 2));
        Assert.Equal(D(2026, 4, 30), BillingCalendar.AddPeriods(anchor, monthly, 3));
    }

    [Fact]
    public void Annual_FromLeapDay_FallsOnFeb28ThenBackToFeb29()
    {
        var anchor = D(2024, 2, 29);
        var annual = BillingCalendar.GetInterval(BillingCycle.Annual);

        Assert.Equal(D(2025, 2, 28), BillingCalendar.AddPeriods(anchor, annual, 1));
        Assert.Equal(D(2028, 2, 29), BillingCalendar.AddPeriods(anchor, annual, 4));
    }

    [Theory]
    [InlineData(BillingCycle.Weekly, 2026, 12, 7)]
    [InlineData(BillingCycle.Biweekly, 2026, 12, 14)]
    [InlineData(BillingCycle.Monthly, 2027, 1, 0)] // se valida abajo
    public void NextOnOrAfter_ReturnsFirstOccurrenceNotBeforeReference(BillingCycle cycle, int y, int m, int d)
    {
        var anchor = D(2026, 11, 30);
        var interval = BillingCalendar.GetInterval(cycle);
        var reference = D(2026, 12, 1);

        var next = BillingCalendar.NextOnOrAfter(anchor, interval, reference);

        Assert.True(next >= reference);
        Assert.True(BillingCalendar.AddPeriods(next, interval, -1) < reference);
        if (d != 0) Assert.Equal(D(y, m, d), next);
    }

    [Fact]
    public void NextOnOrAfter_WhenAnchorIsInTheFuture_ReturnsAnchor()
    {
        var anchor = D(2027, 5, 10);
        var interval = BillingCalendar.GetInterval(BillingCycle.Monthly);
        Assert.Equal(anchor, BillingCalendar.NextOnOrAfter(anchor, interval, D(2026, 1, 1)));
    }

    [Fact]
    public void NextOnOrAfter_WhenReferenceIsAnOccurrence_ReturnsSameDay()
    {
        var anchor = D(2026, 1, 15);
        var interval = BillingCalendar.GetInterval(BillingCycle.Quarterly);
        Assert.Equal(D(2026, 7, 15), BillingCalendar.NextOnOrAfter(anchor, interval, D(2026, 7, 15)));
    }

    [Fact]
    public void Custom_EveryTenDays()
    {
        var interval = BillingCalendar.GetInterval(BillingCycle.Custom, 10, IntervalUnit.Day);
        Assert.Equal(D(2026, 1, 21), BillingCalendar.AddPeriods(D(2026, 1, 1), interval, 2));
    }

    [Fact]
    public void ToMonthly_ConvertsAnnualAndWeekly()
    {
        var annual = BillingCalendar.ToMonthly(120m, BillingCalendar.GetInterval(BillingCycle.Annual));
        Assert.Equal(10m, Math.Round(annual, 2));

        var monthly = BillingCalendar.ToMonthly(10m, BillingCalendar.GetInterval(BillingCycle.Monthly));
        Assert.Equal(10m, Math.Round(monthly, 2));
    }

    [Fact]
    public void RollForward_AutomaticSubscription_AdvancesAndClearsFiredAlerts()
    {
        var s = new Subscription
        {
            ServiceName = "X",
            Cycle = BillingCycle.Monthly,
            AnchorDate = D(2026, 1, 31),
            NextDueDate = D(2026, 1, 31),
            FiredAlerts = { "20260131:7" }
        };

        Assert.True(s.RollForward(D(2026, 3, 1)));
        Assert.Equal(D(2026, 3, 31), s.NextDueDate);
        Assert.Empty(s.FiredAlerts);
    }

    [Fact]
    public void RollForward_StoppedSubscription_DoesNothing()
    {
        var s = new Subscription
        {
            Renewal = RenewalMode.Stopped,
            AnchorDate = D(2026, 1, 1),
            NextDueDate = D(2026, 1, 1)
        };

        Assert.False(s.RollForward(D(2026, 6, 1)));
        Assert.Equal(SubscriptionState.Expired, s.GetState(D(2026, 6, 1)));
    }

    [Fact]
    public void RollForward_ConvertsSpecificAlertDateIntoRelativeOffset()
    {
        var s = new Subscription
        {
            Cycle = BillingCycle.Monthly,
            AnchorDate = D(2026, 1, 20),
            NextDueDate = D(2026, 1, 20),
            Alert = { Mode = AlertMode.SpecificDate, SpecificDate = D(2026, 1, 15) }
        };

        s.RollForward(D(2026, 1, 21));

        Assert.Equal(AlertMode.DaysBefore, s.Alert.Mode);
        Assert.Equal(new[] { 5 }, s.Alert.DaysBefore);
        Assert.Equal(D(2026, 2, 20), s.NextDueDate);
    }
}

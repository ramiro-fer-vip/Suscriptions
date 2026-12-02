using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.Tests;

public class PriceScheduleTests
{
    [Fact]
    public void Discount_FirstTwoPeriods_HalvesThePrice()
    {
        var s = new Subscription
        {
            Price = 20, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = new DateOnly(2026, 1, 1), NextDueDate = new DateOnly(2026, 2, 1),
            PriceRules = { new PriceRule { Kind = PriceRuleKind.DiscountPercent, StartPeriod = 1, PeriodCount = 2, PercentOff = 50 } }
        };
        Assert.Equal(10, PriceSchedule.ForPeriod(s, 1).Amount);
        Assert.Equal(10, PriceSchedule.ForPeriod(s, 2).Amount);
        Assert.Equal(20, PriceSchedule.ForPeriod(s, 3).Amount);
    }

    [Fact]
    public void Skip_SecondPeriod_AndFree_FirstThree()
    {
        var s = new Subscription
        {
            Price = 15, Kind = SubscriptionKind.Paid, Cycle = BillingCycle.Monthly,
            AnchorDate = new DateOnly(2026, 1, 1), NextDueDate = new DateOnly(2026, 2, 1),
            PriceRules =
            {
                new PriceRule { Kind = PriceRuleKind.FreePeriods, StartPeriod = 1, PeriodCount = 3 },
                new PriceRule { Kind = PriceRuleKind.SkipPeriod, StartPeriod = 4 }
            }
        };
        Assert.True(PriceSchedule.ForPeriod(s, 1).Free);
        Assert.True(PriceSchedule.ForPeriod(s, 4).Skipped);
        Assert.Equal(15, PriceSchedule.ForPeriod(s, 5).Amount);
    }

    [Fact]
    public void Lifetime_HasNoScheduleAlerts()
    {
        var s = new Subscription { Kind = SubscriptionKind.Lifetime, HasSchedule = false, Price = 99 };
        Assert.Empty(AlertEngine.GetEffectiveOffsets(s, new AppSettings()));
        Assert.Equal(SubscriptionState.Active, s.GetState(DateOnly.FromDateTime(DateTime.Today)));
    }

    [Fact]
    public void Attention_IncludesWithinThreeDays_EvenWithoutAlerts()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var data = new AppData();
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Soon", NextDueDate = today.AddDays(2), AnchorDate = today.AddDays(2),
            Alert = new AlertSettings { Enabled = false }
        });
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Later", NextDueDate = today.AddDays(10), AnchorDate = today.AddDays(10),
            Alert = new AlertSettings { Enabled = false }
        });
        var items = AlertEngine.AttentionItems(data, today);
        Assert.Contains(items, x => x.Sub?.ServiceName == "Soon");
        Assert.DoesNotContain(items, x => x.Sub?.ServiceName == "Later");
    }
}

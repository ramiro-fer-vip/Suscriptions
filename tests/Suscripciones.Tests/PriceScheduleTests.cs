using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.Tests;

public class PriceScheduleTests
{
    [Fact]
    public void Discount_ForTwoMonths_ThenNormalPrice()
    {
        var start = new DateOnly(2026, 1, 1);
        var s = new Subscription
        {
            Price = 20, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = start, NextDueDate = start.AddMonths(1), StartDate = start,
            PriceRules =
            {
                new PriceRule
                {
                    Kind = PriceRuleKind.DiscountPercent, StartDate = start,
                    DurationValue = 2, DurationUnit = IntervalUnit.Month, PercentOff = 50
                }
            }
        };
        Assert.Equal(10, PriceSchedule.ForDue(s, start).Amount);
        Assert.Equal(10, PriceSchedule.ForDue(s, start.AddMonths(1)).Amount);
        Assert.Equal(20, PriceSchedule.ForDue(s, start.AddMonths(2)).Amount);
        Assert.False(PriceSchedule.HasActivePromo(s, start.AddMonths(2)));
    }

    [Fact]
    public void FreeTime_ThreeMonths_ThenPaid()
    {
        var start = new DateOnly(2026, 1, 1);
        var s = new Subscription
        {
            Price = 15, Kind = SubscriptionKind.Paid, Cycle = BillingCycle.Monthly,
            AnchorDate = start, NextDueDate = start.AddMonths(1), StartDate = start,
            PriceRules =
            {
                new PriceRule
                {
                    Kind = PriceRuleKind.FreeTime, StartDate = start,
                    DurationValue = 3, DurationUnit = IntervalUnit.Month
                }
            }
        };
        Assert.True(PriceSchedule.ForDue(s, start).Free);
        Assert.True(PriceSchedule.ForDue(s, start.AddMonths(2)).Free);
        Assert.Equal(15, PriceSchedule.ForDue(s, start.AddMonths(3)).Amount);
    }

    [Fact]
    public void PlanUpgrade_ShowsPromoPlan_ThenReverts()
    {
        var start = new DateOnly(2026, 1, 1);
        var s = new Subscription
        {
            PlanName = "Basic", Price = 10, Cycle = BillingCycle.Monthly,
            AnchorDate = start, NextDueDate = start.AddMonths(1), StartDate = start,
            PriceRules =
            {
                new PriceRule
                {
                    Kind = PriceRuleKind.PlanUpgrade, StartDate = start,
                    DurationValue = 1, DurationUnit = IntervalUnit.Month,
                    UpgradePlanName = "Pro"
                }
            }
        };
        Assert.Equal("Pro", PriceSchedule.EffectivePlanName(s, start));
        Assert.Equal("Basic", PriceSchedule.EffectivePlanName(s, start.AddMonths(1)));
        Assert.Equal(new DateOnly(2026, 2, 1), PriceSchedule.NextPromoEnd(s, start));
    }

    [Fact]
    public void MigrateLegacy_FreePeriods_AndSkip_BecomeFreeTime()
    {
        var start = new DateOnly(2026, 1, 1);
        var s = new Subscription
        {
            Price = 15, Cycle = BillingCycle.Monthly,
            AnchorDate = start, NextDueDate = start.AddMonths(1),
            PriceRules =
            {
                new PriceRule { Kind = PriceRuleKind.FreePeriods, StartPeriod = 1, PeriodCount = 3 },
                new PriceRule { Kind = PriceRuleKind.SkipPeriod, StartPeriod = 4 }
            }
        };
        PriceSchedule.MigrateLegacyRules(s);
        Assert.All(s.PriceRules, r => Assert.Equal(PriceRuleKind.FreeTime, r.Kind));
        Assert.Equal(3, s.PriceRules[0].DurationValue);
        Assert.Equal(IntervalUnit.Month, s.PriceRules[0].DurationUnit);
        Assert.True(PriceSchedule.ForDue(s, start).Free);
    }

    [Fact]
    public void Lifetime_HasNoScheduleAlerts()
    {
        var s = new Subscription { Kind = SubscriptionKind.Lifetime, HasSchedule = false, Price = 99 };
        Assert.Empty(AlertEngine.GetEffectiveOffsets(s, new AppSettings()));
        Assert.Equal(SubscriptionState.Active, s.GetState(DateOnly.FromDateTime(DateTime.Today)));
    }

    [Fact]
    public void Attention_IncludesActivePromo_AndDetailMentionsRevert()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var data = new AppData();
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "PromoSub", NextDueDate = today.AddDays(20), AnchorDate = today.AddDays(20),
            PlanName = "Basic", Price = 12, Currency = "USD",
            Alert = new AlertSettings { Enabled = false },
            PriceRules =
            {
                new PriceRule
                {
                    Kind = PriceRuleKind.DiscountPercent, StartDate = today,
                    DurationValue = 1, DurationUnit = IntervalUnit.Month, PercentOff = 50
                }
            }
        });
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "Later", NextDueDate = today.AddDays(10), AnchorDate = today.AddDays(10),
            Alert = new AlertSettings { Enabled = false }
        });

        var items = AlertEngine.AttentionItems(data, today);
        Assert.Contains(items, x => x.Sub?.ServiceName == "PromoSub");
        Assert.DoesNotContain(items, x => x.Sub?.ServiceName == "Later");

        var detail = PriceSchedule.AttentionPromoDetail(data.Subscriptions[0], today);
        Assert.NotNull(detail);
        Assert.Contains("50", detail);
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

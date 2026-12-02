using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.Tests;

public class PriceScheduleTests
{
    [Fact]
    public void Discount_RegularBasis_HalvesListedPrice()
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
                    DurationValue = 2, DurationUnit = IntervalUnit.Month, PercentOff = 50,
                    PriceBasis = PriceAmountBasis.Regular
                }
            }
        };
        Assert.Equal(10, PriceSchedule.ForDue(s, start).Amount);
        Assert.Equal(20, PriceSchedule.ForDue(s, start).RegularAmount);
        Assert.Equal(20, PriceSchedule.ForDue(s, start.AddMonths(2)).Amount);
    }

    [Fact]
    public void Discount_CurrentBasis_ListedPriceIsWhatYouPayNow()
    {
        var start = new DateOnly(2026, 1, 1);
        var s = new Subscription
        {
            Price = 10, Currency = "USD", Cycle = BillingCycle.Monthly,
            AnchorDate = start, NextDueDate = start, StartDate = start,
            PriceRules =
            {
                new PriceRule
                {
                    Kind = PriceRuleKind.DiscountPercent, StartDate = start,
                    DurationValue = 1, DurationUnit = IntervalUnit.Month, PercentOff = 50,
                    PriceBasis = PriceAmountBasis.Current
                }
            }
        };
        var now = PriceSchedule.ForDue(s, start);
        Assert.Equal(10, now.Amount);
        Assert.Equal(20, now.RegularAmount);
        Assert.Equal(20, PriceSchedule.RegularAmount(s));
        Assert.Equal(20, PriceSchedule.ForDue(s, start.AddMonths(1)).Amount);
    }

    [Fact]
    public void FreeTime_FromStart_ThenPay()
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
                    DurationValue = 3, DurationUnit = IntervalUnit.Month,
                    FreePhase = FreeTimePhase.FromStart
                }
            }
        };
        Assert.True(PriceSchedule.ForDue(s, start).Free);
        Assert.Equal(15, PriceSchedule.ForDue(s, start.AddMonths(3)).Amount);
    }

    [Fact]
    public void FreeTime_AfterFirstPayment_FirstDueIsPaid()
    {
        var start = new DateOnly(2026, 1, 1);
        var s = new Subscription
        {
            Price = 15, Kind = SubscriptionKind.Paid, Cycle = BillingCycle.Monthly,
            AnchorDate = start, NextDueDate = start, StartDate = start,
            PriceRules =
            {
                new PriceRule
                {
                    Kind = PriceRuleKind.FreeTime, StartDate = start,
                    DurationValue = 1, DurationUnit = IntervalUnit.Month,
                    FreePhase = FreeTimePhase.AfterFirstPayment
                }
            }
        };
        Assert.Equal(15, PriceSchedule.ForDue(s, start).Amount);
        Assert.True(PriceSchedule.ForDue(s, start.AddDays(15)).Free);
        Assert.Equal(15, PriceSchedule.ForDue(s, start.AddMonths(1)).Amount);
    }

    [Fact]
    public void FreeTime_PayFromDate_OverridesDuration()
    {
        var start = new DateOnly(2026, 1, 1);
        var payFrom = new DateOnly(2026, 4, 1);
        var s = new Subscription
        {
            Price = 12, Cycle = BillingCycle.Monthly,
            AnchorDate = start, NextDueDate = start, StartDate = start,
            PriceRules =
            {
                new PriceRule
                {
                    Kind = PriceRuleKind.FreeTime, StartDate = start,
                    DurationValue = 99, DurationUnit = IntervalUnit.Month,
                    PayFromDate = payFrom
                }
            }
        };
        Assert.True(PriceSchedule.ForDue(s, start).Free);
        Assert.Equal(12, PriceSchedule.ForDue(s, payFrom).Amount);
        Assert.Equal(payFrom, PriceSchedule.PayFromDate(s, s.PriceRules[0]));
    }

    [Fact]
    public void PlanUpgrade_ShowsPromoThenAfterPlan()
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
                    DurationValue = 3, DurationUnit = IntervalUnit.Month,
                    UpgradePlanName = "Pro", AfterPlanName = "Basic"
                }
            }
        };
        Assert.Equal("Pro", PriceSchedule.EffectivePlanName(s, start));
        Assert.Equal("Basic", PriceSchedule.EffectivePlanName(s, start.AddMonths(3)));
        Assert.Equal("Basic", PriceSchedule.AfterPromoPlanName(s));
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
    public void Attention_IncludesActivePromo_AndSummaryMentionsFinalPrice()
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
                    DurationValue = 1, DurationUnit = IntervalUnit.Month, PercentOff = 50,
                    PriceBasis = PriceAmountBasis.Regular
                }
            }
        });

        Assert.Contains(AlertEngine.AttentionItems(data, today), x => x.Sub?.ServiceName == "PromoSub");
        var detail = PriceSchedule.PromoPriceSummary(data.Subscriptions[0], today);
        Assert.NotNull(detail);
        Assert.Contains("12", detail);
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

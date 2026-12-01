using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.Tests;

public class AlertEngineTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static AppData DataWith(Subscription s)
    {
        var data = new AppData();
        data.Subscriptions.Add(s);
        return data;
    }

    private static Subscription Sub(DateOnly due) => new()
    {
        ServiceName = "Netflix",
        NextDueDate = due,
        AnchorDate = due
    };

    [Fact]
    public void Default_IsSevenDaysBefore()
    {
        var s = Sub(D(2026, 12, 20));
        var offsets = AlertEngine.GetEffectiveOffsets(s, new AppSettings());
        Assert.Equal(new[] { 7 }, offsets);
    }

    [Fact]
    public void NoNotice_BeforeAlertMoment()
    {
        var data = DataWith(Sub(D(2026, 12, 20)));
        // 7 días antes = 13/12 a las 09:00
        Assert.Empty(AlertEngine.Collect(data, new DateTime(2026, 12, 13, 8, 59, 0)));
    }

    [Fact]
    public void Notice_AtAlertMoment_AndNotRepeatedAfterMarkFired()
    {
        var data = DataWith(Sub(D(2026, 12, 20)));
        var now = new DateTime(2026, 12, 13, 9, 0, 0);

        var notices = AlertEngine.Collect(data, now);
        var notice = Assert.Single(notices);
        Assert.Contains("en 7 días", notice.Message);

        AlertEngine.MarkFired(data, notice, now);
        Assert.Empty(AlertEngine.Collect(data, now.AddHours(5)));
        Assert.Single(data.AlertLog);
    }

    [Fact]
    public void MultipleOffsets_FireIndependently()
    {
        var s = Sub(D(2026, 12, 20));
        s.Alert.Mode = AlertMode.DaysBefore;
        s.Alert.DaysBefore = new List<int> { 7, 1 };
        var data = DataWith(s);

        var first = Assert.Single(AlertEngine.Collect(data, new DateTime(2026, 12, 13, 10, 0, 0)));
        AlertEngine.MarkFired(data, first, new DateTime(2026, 12, 13, 10, 0, 0));

        Assert.Empty(AlertEngine.Collect(data, new DateTime(2026, 12, 15, 10, 0, 0)));

        var second = Assert.Single(AlertEngine.Collect(data, new DateTime(2026, 12, 19, 10, 0, 0)));
        Assert.Contains("mañana", second.Message);
    }

    [Fact]
    public void SpecificDate_FiresOnThatDay()
    {
        var s = Sub(D(2026, 12, 20));
        s.Alert.Mode = AlertMode.SpecificDate;
        s.Alert.SpecificDate = D(2026, 12, 18);
        var data = DataWith(s);

        Assert.Empty(AlertEngine.Collect(data, new DateTime(2026, 12, 17, 23, 0, 0)));
        Assert.Single(AlertEngine.Collect(data, new DateTime(2026, 12, 18, 9, 30, 0)));
    }

    [Fact]
    public void CustomTimeOfDay_IsRespected()
    {
        var s = Sub(D(2026, 12, 20));
        s.Alert.TimeOfDay = new TimeOnly(18, 30);
        var data = DataWith(s);

        Assert.Empty(AlertEngine.Collect(data, new DateTime(2026, 12, 13, 12, 0, 0)));
        Assert.Single(AlertEngine.Collect(data, new DateTime(2026, 12, 13, 18, 30, 0)));
    }

    [Fact]
    public void DisabledAlerts_ProduceNothing()
    {
        var s = Sub(D(2026, 12, 20));
        s.Alert.Enabled = false;
        Assert.Empty(AlertEngine.Collect(DataWith(s), new DateTime(2026, 12, 19, 12, 0, 0)));
    }

    [Fact]
    public void StoppedRenewal_UsesEndingWording()
    {
        var s = Sub(D(2026, 12, 20));
        s.Renewal = RenewalMode.Stopped;
        var notice = Assert.Single(AlertEngine.Collect(DataWith(s), new DateTime(2026, 12, 14, 9, 0, 0)));
        Assert.Contains("termina", notice.Message);
        Assert.Contains("detenida", notice.Message);
    }

    [Fact]
    public void ExpiredSubscription_ProducesNothing()
    {
        var s = Sub(D(2026, 12, 20));
        s.Renewal = RenewalMode.Stopped;
        Assert.Empty(AlertEngine.Collect(DataWith(s), new DateTime(2026, 12, 21, 9, 0, 0)));
    }

    [Fact]
    public void CardExpiry_AlertsThirtyDaysBeforeByDefault_AndMentionsSubscriptions()
    {
        var card = new PaymentCard { Brand = "Visa", Last4 = "4242", ExpiryMonth = 12, ExpiryYear = 2026 };
        var data = new AppData();
        data.Cards.Add(card);
        var s = Sub(D(2027, 1, 5));
        s.CardId = card.Id;
        data.Subscriptions.Add(s);

        // caduca 31/12/2026 -> aviso 01/12/2026 09:00
        Assert.DoesNotContain(AlertEngine.Collect(data, new DateTime(2026, 12, 1, 8, 0, 0)), n => n.Source == AlertSource.Card);

        var notice = Assert.Single(AlertEngine.Collect(data, new DateTime(2026, 12, 1, 9, 0, 0)), n => n.Source == AlertSource.Card);
        Assert.Contains("4242", notice.Message);
        Assert.Contains("Netflix", notice.Message);

        AlertEngine.MarkFired(data, notice, DateTime.Now);
        Assert.DoesNotContain(AlertEngine.Collect(data, new DateTime(2026, 12, 2, 9, 0, 0)), n => n.Source == AlertSource.Card);
    }

    [Fact]
    public void Card_ExpiryDate_IsLastDayOfMonth()
    {
        Assert.Equal(D(2028, 2, 29), new PaymentCard { ExpiryMonth = 2, ExpiryYear = 2028 }.ExpiryDate);
    }
}

using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.Tests;

public sealed class DataStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "susc-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Load_WithoutFile_ReturnsDefaults_WithFourCardBrands()
    {
        var data = new DataStore(_dir).Load();
        Assert.Equal(7, data.Settings.DefaultAlertDays);
        Assert.Equal(new[] { "Visa", "Mastercard", "Diners", "American Express" }, data.Settings.CardBrands);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsEverything()
    {
        var store = new DataStore(_dir);
        var data = store.Load();
        var card = new PaymentCard { Brand = "Diners", Last4 = "0005", Bank = "Banco X", ExpiryMonth = 5, ExpiryYear = 2029 };
        data.Cards.Add(card);
        data.Subscriptions.Add(new Subscription
        {
            ServiceName = "ChatGPT",
            SubscribedVia = "App Store",
            PlanName = "Pro",
            PlanFeatures = "Modelos avanzados",
            Price = 20m,
            Cycle = BillingCycle.Custom,
            CustomEvery = 3,
            CustomUnit = IntervalUnit.Week,
            CardId = card.Id,
            Renewal = RenewalMode.Stopped,
            NextDueDate = new DateOnly(2027, 1, 31),
            Benefits = { new PlanBenefit { Kind = BenefitKind.Credits, Amount = 500 } },
            Alert = { Mode = AlertMode.DaysBefore, DaysBefore = { 3 }, TimeOfDay = new TimeOnly(20, 15) }
        });
        store.Save(data);
        store.Save(data); // segunda vez: ejercita File.Replace

        var loaded = new DataStore(_dir).Load();
        var s = Assert.Single(loaded.Subscriptions);
        Assert.Equal("ChatGPT", s.ServiceName);
        Assert.Equal(BillingCycle.Custom, s.Cycle);
        Assert.Equal(RenewalMode.Stopped, s.Renewal);
        Assert.Equal(new DateOnly(2027, 1, 31), s.NextDueDate);
        Assert.Equal(new TimeOnly(20, 15), s.Alert.TimeOfDay);
        Assert.Equal(BenefitKind.Credits, Assert.Single(s.Benefits).Kind);
        Assert.Equal(card.Id, s.CardId);
        Assert.Equal("0005", Assert.Single(loaded.Cards).Last4);
    }

    [Fact]
    public void Load_FillsCardStartAlert_AndRoundTripsCertificate()
    {
        var store = new DataStore(_dir);
        var data = store.Load();
        data.Cards.Add(new PaymentCard
        {
            Brand = "Visa",
            Last4 = "4242",
            StartDate = new DateOnly(2026, 1, 15)
        });
        data.Certificates.Add(new Certificate
        {
            Name = "Firma",
            Issuer = "ACME",
            ExpiryDate = new DateOnly(2027, 6, 1),
            ImageFile = "cert.png"
        });
        store.Save(data);

        var loaded = new DataStore(_dir).Load();
        var card = Assert.Single(loaded.Cards);
        Assert.Equal(new DateOnly(2026, 1, 15), card.StartDate);
        Assert.Equal(new DateOnly(2026, 12, 15), card.StartAlertDate);
        var cert = Assert.Single(loaded.Certificates);
        Assert.Equal("Firma", cert.Name);
        Assert.Equal("ACME", cert.Issuer);
        Assert.Equal(new DateOnly(2027, 6, 1), cert.ExpiryDate);
        Assert.Equal("cert.png", cert.ImageFile);
    }

    [Fact]
    public void Load_CorruptFile_IsBackedUpAndDefaultsReturned()
    {
        var store = new DataStore(_dir);
        File.WriteAllText(Path.Combine(_dir, "data.json"), "{ not json");

        var data = store.Load();

        Assert.Empty(data.Subscriptions);
        Assert.Single(Directory.GetFiles(_dir, "data.corrupto-*.json"));
    }

    [Fact]
    public void ImportImage_CopiesFile_AndRejectsUnknownExtensions()
    {
        var store = new DataStore(_dir);
        var src = Path.Combine(_dir, "logo.png");
        File.WriteAllBytes(src, new byte[] { 1, 2, 3 });

        var name = store.ImportImage(src);
        Assert.NotNull(store.GetImagePath(name));

        store.DeleteImage(name);
        Assert.Null(store.GetImagePath(name));

        var bad = Path.Combine(_dir, "x.exe");
        File.WriteAllBytes(bad, new byte[] { 1 });
        Assert.Throws<InvalidOperationException>(() => { store.ImportImage(bad); });
    }
}


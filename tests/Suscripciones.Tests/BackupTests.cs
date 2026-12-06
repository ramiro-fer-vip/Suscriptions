using Suscripciones.App.ViewModels;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.Tests;

public sealed class BackupTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "susc-bak-" + Guid.NewGuid().ToString("N"));
    private readonly List<MainViewModel> _vms = new();

    public BackupTests() => Loc.SetLanguage("es");

    public void Dispose()
    {
        foreach (var vm in _vms) vm.Dispose();
        Loc.SetLanguage("es");
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private MainViewModel CreateVm(FakeDialogs? dialogs = null)
    {
        var vm = new MainViewModel(new DataStore(_dir), dialogs ?? new FakeDialogs());
        _vms.Add(vm);
        return vm;
    }

    private static string TinyPng(string folder)
    {
        Directory.CreateDirectory(folder);
        var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        var path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".png");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    [Fact]
    public void ExportImport_Json_RoundTripsSubscriptionsAndSettings()
    {
        var store = new DataStore(_dir);
        var data = new AppData();
        data.Settings.DefaultAlertDays = 11;
        data.Settings.Language = "en";
        data.Subscriptions.Add(new Subscription { ServiceName = "Netflix", Price = 15.49m, Currency = "USD" });
        data.Cards.Add(new PaymentCard { Brand = "Visa", Last4 = "4242", ExpiryMonth = 12, ExpiryYear = 2030 });
        store.Save(data);

        var json = Path.Combine(_dir, "backup.json");
        store.ExportBackup(store.Load(), json);

        var other = Path.Combine(Path.GetTempPath(), "susc-bak2-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store2 = new DataStore(other);
            var imported = store2.ImportBackup(json);
            Assert.Equal(11, imported.Settings.DefaultAlertDays);
            Assert.Equal("en", imported.Settings.Language);
            Assert.Equal("Netflix", Assert.Single(imported.Subscriptions).ServiceName);
            Assert.Equal("4242", Assert.Single(imported.Cards).Last4);
        }
        finally
        {
            if (Directory.Exists(other)) Directory.Delete(other, recursive: true);
        }
    }

    [Fact]
    public void ExportImport_Zip_IncludesImages()
    {
        var store = new DataStore(_dir);
        var subImage = store.ImportImage(TinyPng(_dir));
        var cardImage = store.ImportImage(TinyPng(_dir));
        var data = new AppData();
        data.Subscriptions.Add(new Subscription { ServiceName = "Spotify", ImageFile = subImage });
        data.Cards.Add(new PaymentCard { Brand = "Visa", Last4 = "1111", ImageFile = cardImage });
        store.Save(data);

        var zip = Path.Combine(_dir, "backup.zip");
        store.ExportBackup(store.Load(), zip);

        var other = Path.Combine(Path.GetTempPath(), "susc-bak3-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store2 = new DataStore(other);
            var imported = store2.ImportBackup(zip);
            var sub = Assert.Single(imported.Subscriptions);
            Assert.Equal("Spotify", sub.ServiceName);
            Assert.NotNull(store2.GetImagePath(sub.ImageFile));
            var card = Assert.Single(imported.Cards);
            Assert.Equal(cardImage, card.ImageFile);
            Assert.NotNull(store2.GetImagePath(card.ImageFile));
        }
        finally
        {
            if (Directory.Exists(other)) Directory.Delete(other, recursive: true);
        }
    }

    [Fact]
    public void MainViewModel_Import_ReplacesInMemoryData_AndPersists()
    {
        var dialogs = new FakeDialogs { ConfirmResult = true };
        var vm = CreateVm(dialogs);
        vm.Data.Subscriptions.Add(new Subscription { ServiceName = "Old" });
        vm.Data.Settings.DefaultAlertDays = 3;

        var exportDir = Path.Combine(_dir, "out");
        Directory.CreateDirectory(exportDir);
        var backup = Path.Combine(exportDir, "x.json");
        var foreign = new AppData();
        foreign.Settings.DefaultAlertDays = 21;
        foreign.Settings.Language = "de";
        foreign.Subscriptions.Add(new Subscription { ServiceName = "Imported" });
        new DataStore(Path.Combine(_dir, "tmp")).ExportBackup(foreign, backup);

        dialogs.ImportPath = backup;
        vm.ImportDataCommand.Execute(null);

        Assert.Equal("Imported", Assert.Single(vm.Data.Subscriptions).ServiceName);
        Assert.Equal(21, vm.Data.Settings.DefaultAlertDays);
        Assert.Equal("de", Loc.Language);
        Assert.Equal(21, vm.Settings.DefaultAlertDays);

        var reloaded = new DataStore(_dir).Load();
        Assert.Equal("Imported", Assert.Single(reloaded.Subscriptions).ServiceName);
    }

    [Fact]
    public void Import_InvalidFile_ShowsError_AndKeepsData()
    {
        var dialogs = new FakeDialogs { ConfirmResult = true };
        var vm = CreateVm(dialogs);
        vm.Data.Subscriptions.Add(new Subscription { ServiceName = "Keep" });

        var bad = Path.Combine(_dir, "bad.json");
        File.WriteAllText(bad, "{ not json");
        dialogs.ImportPath = bad;
        vm.ImportDataCommand.Execute(null);

        Assert.Equal("Keep", Assert.Single(vm.Data.Subscriptions).ServiceName);
        Assert.NotEmpty(dialogs.Errors);
    }
}

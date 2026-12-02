using System.Globalization;
using System.Text.RegularExpressions;
using Suscripciones.App.ViewModels;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;
using Suscripciones.Core.Services;

namespace Suscripciones.Tests;

public sealed class LocalizationTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "susc-loc-" + Guid.NewGuid().ToString("N"));

    private readonly List<MainViewModel> _vms = new();

    private MainViewModel NewVm()
    {
        var vm = new MainViewModel(new DataStore(_dir), new FakeDialogs());
        _vms.Add(vm);
        return vm;
    }

    public void Dispose()
    {
        foreach (var vm in _vms) vm.Dispose();
        Loc.SetLanguage("es");
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static readonly Regex Placeholder = new(@"\{(\d+)\}", RegexOptions.Compiled);

    private static string[] Placeholders(string text) =>
        Placeholder.Matches(text).Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x).ToArray();

    public static IEnumerable<object[]> OtherLanguages() =>
        Loc.Supported.Where(l => l.Code != "es").Select(l => new object[] { l.Code });

    [Theory]
    [MemberData(nameof(OtherLanguages))]
    public void EveryLanguage_HasSameKeys_AndPlaceholders_AsSpanish(string code)
    {
        var es = Loc.Table("es");
        var other = Loc.Table(code);

        Assert.Empty(es.Keys.Except(other.Keys));
        Assert.Empty(other.Keys.Except(es.Keys));

        foreach (var (key, value) in es)
        {
            Assert.False(string.IsNullOrWhiteSpace(other[key]), $"{code}:{key} vacío");
            Assert.True(Placeholders(value).SequenceEqual(Placeholders(other[key])),
                $"{code}:{key} tiene marcadores distintos ({string.Join(",", Placeholders(value))} vs {string.Join(",", Placeholders(other[key]))})");
        }
    }

    [Fact]
    public void AllTranslations_CanBeFormatted()
    {
        foreach (var lang in Loc.Supported)
            foreach (var (key, value) in Loc.Table(lang.Code))
                _ = string.Format(CultureInfo.InvariantCulture, value, "a", "b", "c", "d", "e");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Suscripciones.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }

    [Fact]
    public void KeysUsedInCodeAndXaml_ExistInEveryLanguage()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var used = new HashSet<string>();
        var literal = new Regex("\"([A-Z][a-z][A-Za-z0-9]*_[A-Za-z0-9]+)\"");
        var markup = new Regex(@"\{loc:T\s+([A-Za-z0-9_]+)\}");

        foreach (var file in Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
            var ext = Path.GetExtension(file);
            if (ext == ".cs")
                foreach (Match m in literal.Matches(File.ReadAllText(file))) used.Add(m.Groups[1].Value);
            else if (ext == ".xaml")
                foreach (Match m in markup.Matches(File.ReadAllText(file))) used.Add(m.Groups[1].Value);
        }

        Assert.NotEmpty(used);
        foreach (var lang in Loc.Supported)
        {
            var table = Loc.Table(lang.Code);
            var missing = used.Where(k => !table.ContainsKey(k)).OrderBy(k => k).ToList();
            Assert.True(missing.Count == 0, $"Faltan claves en {lang.Code}: {string.Join(", ", missing)}");
        }

        // Y no deben quedar claves huérfanas en los archivos de idioma.
        var unused = Loc.Table("es").Keys.Where(k => !used.Contains(k)).OrderBy(k => k).ToList();
        Assert.True(unused.Count == 0, $"Claves sin usar: {string.Join(", ", unused)}");
    }

    [Theory]
    [InlineData("es-EC", "es")]
    [InlineData("en-GB", "en")]
    [InlineData("it-CH", "it")]
    [InlineData("de-AT", "de")]
    [InlineData("fr-CA", "fr")]
    [InlineData("pt-BR", "en")]   // no soportado: inglés
    [InlineData("ja-JP", "en")]
    public void Detect_MapsSystemLanguage_ToSupportedOrEnglish(string culture, string expected) =>
        Assert.Equal(expected, Loc.Detect(new CultureInfo(culture)));

    [Fact]
    public void SetLanguage_SwitchesTexts_RaisesEvent_AndUsesCultureForDates()
    {
        var changes = 0;
        void Handler() => changes++;
        Loc.LanguageChanged += Handler;
        try
        {
            Loc.SetLanguage("en");
            Assert.Equal("en", Loc.Language);
            Assert.Equal("Cancel", Loc.T("Common_Cancel"));

            Loc.SetLanguage("de");
            Assert.Equal("Abbrechen", Loc.T("Common_Cancel"));
            Assert.Equal("de", Loc.Culture.TwoLetterISOLanguageName);

            Loc.SetLanguage("fr");
            Assert.Equal("Annuler", Loc.T("Common_Cancel"));

            Loc.SetLanguage("it");
            Assert.Equal("Annulla", Loc.T("Common_Cancel"));

            Loc.SetLanguage("it"); // sin cambio: no hay evento
            Assert.Equal(4, changes);

            Loc.SetLanguage("xx"); // desconocido: cae al idioma del sistema, nunca falla
            Assert.Contains(Loc.Language, Loc.Supported.Select(l => l.Code));
        }
        finally
        {
            Loc.LanguageChanged -= Handler;
        }
    }

    [Fact]
    public void UnknownKey_ReturnsKey()
    {
        Assert.Equal("No_Such_Key", Loc.T("No_Such_Key"));
    }

    [Fact]
    public void AlertTexts_FollowTheLanguage()
    {
        var due = DateOnly.FromDateTime(DateTime.Today).AddDays(7);
        var data = new AppData();
        data.Subscriptions.Add(new Subscription { ServiceName = "Netflix", NextDueDate = due, AnchorDate = due, Price = 10, Currency = "USD" });
        var now = DateTime.Today.AddHours(23);

        Loc.SetLanguage("en");
        Assert.Contains("in 7 days", Assert.Single(AlertEngine.Collect(data, now)).Message);
        Loc.SetLanguage("de");
        Assert.Contains("in 7 Tagen", Assert.Single(AlertEngine.Collect(data, now)).Message);
        Loc.SetLanguage("fr");
        Assert.Contains("dans 7 jours", Assert.Single(AlertEngine.Collect(data, now)).Message);
        Loc.SetLanguage("it");
        Assert.Contains("tra 7 giorni", Assert.Single(AlertEngine.Collect(data, now)).Message);
    }

    [Fact]
    public void BillingDescriptions_AreTranslated()
    {
        var s = new Subscription { Cycle = BillingCycle.Custom, CustomEvery = 3, CustomUnit = IntervalUnit.Month };
        Loc.SetLanguage("en");
        Assert.Equal("Every 3 months", BillingCalendar.Describe(s));
        Loc.SetLanguage("de");
        Assert.Equal("Alle 3 Monate", BillingCalendar.Describe(s));
        Loc.SetLanguage("es");
        Assert.Equal("Cada 3 meses", BillingCalendar.Describe(s));
    }

    [Fact]
    public void MainViewModel_SelectLanguage_Persists_Refreshes_AndOffersAutoPlusFive()
    {
        var vm = NewVm();

        Assert.Equal(6, vm.LanguageOptions.Count);
        Assert.True(vm.LanguageOptions[0].IsAuto);
        Assert.True(vm.LanguageOptions[0].IsSelected); // por defecto: automático

        vm.SelectLanguage("de");
        Assert.Equal("de", Loc.Language);
        Assert.Equal("de", vm.CurrentFlag);
        Assert.Equal("Alle", vm.FilterOptions[0].Label);
        Assert.Equal("de", Assert.Single(vm.LanguageOptions, o => o.IsSelected).Code);
        Assert.Equal("de", new DataStore(_dir).Load().Settings.Language);

        vm.SelectLanguage("en");
        Assert.Equal("All", vm.FilterOptions[0].Label);
        Assert.Equal("all", vm.Filter.Label.ToLowerInvariant());

        vm.SelectLanguage(Loc.Auto);
        Assert.Equal(Loc.DetectedLanguage, Loc.Language);
        Assert.True(vm.LanguageOptions[0].IsSelected);
        Assert.Equal(Loc.Auto, new DataStore(_dir).Load().Settings.Language);
    }

    [Fact]
    public void MainViewModel_StartsInSavedLanguage()
    {
        var store = new DataStore(_dir);
        var data = new AppData();
        data.Settings.Language = "fr";
        store.Save(data);

        var vm = NewVm();
        Assert.Equal("fr", Loc.Language);
        Assert.Equal("fr", vm.CurrentFlag);
        Assert.Equal("Tous", vm.FilterOptions[0].Label);
    }
}

using Suscripciones.App.Services;
using Suscripciones.Core.Models;

namespace Suscripciones.Tests;

public sealed class ThemeTests
{
    [Theory]
    [InlineData("#10B981", 0x10, 0xB9, 0x81)]
    [InlineData("FF6A00", 0xFF, 0x6A, 0x00)]
    public void ColorHex_ParsesRgb(string hex, int r, int g, int b)
    {
        Assert.True(ColorHex.TryParse(hex, out var a, out var pr, out var pg, out var pb));
        Assert.Equal(255, a);
        Assert.Equal((byte)r, pr);
        Assert.Equal((byte)g, pg);
        Assert.Equal((byte)b, pb);
    }

    [Fact]
    public void ColorHex_RejectsInvalid() =>
        Assert.False(ColorHex.TryParse("#ZZZZZZ", out _, out _, out _, out _));

    [Fact]
    public void ColorHex_ParsesArgb()
    {
        Assert.True(ColorHex.TryParse("#80FF6A00", out var a, out var r, out var g, out var b));
        Assert.Equal(0x80, a);
        Assert.Equal(0xFF, r);
        Assert.Equal(0x6A, g);
        Assert.Equal(0x00, b);
    }

    [Fact]
    public void ThemeService_HasFiveColorPresets()
    {
        Assert.Equal(5, ThemeService.Presets.Count);
        Assert.Contains(ThemeService.Presets, p => p.Id == ThemeIds.MidnightBlue);
        Assert.Contains(ThemeService.Presets, p => p.Id == ThemeIds.Emerald);
        Assert.Contains(ThemeService.Presets, p => p.Id == ThemeIds.ElectricBlue);
        Assert.Contains(ThemeService.Presets, p => p.Id == ThemeIds.ElectricOrange);
        Assert.Contains(ThemeService.Presets, p => p.Id == ThemeIds.Amethyst);
    }

    [Fact]
    public void Resolve_SystemLightDark_HaveNoCustomPalette()
    {
        foreach (var id in new[] { ThemeIds.System, ThemeIds.Light, ThemeIds.Dark })
        {
            var resolved = ThemeService.Resolve(new AppSettings { ThemeId = id });
            Assert.Equal(id, resolved.Id);
            Assert.False(resolved.IsCustomPalette);
            Assert.NotEqual(resolved.DaysBadge, resolved.DaysBadgeText);
            Assert.NotEqual(resolved.CriticalBadge, resolved.CriticalBadgeText);
        }
    }

    [Fact]
    public void Resolve_Preset_UsesDarkModeAndFullPalette()
    {
        var resolved = ThemeService.Resolve(new AppSettings { ThemeId = ThemeIds.Emerald });
        Assert.Equal(ThemeIds.Emerald, resolved.Id);
        Assert.Equal(System.Windows.ThemeMode.Dark, resolved.Mode);
        Assert.True(resolved.IsCustomPalette);
        Assert.Equal(0x10, resolved.Accent.R);
        Assert.NotEqual(default, resolved.WindowBackground);
        Assert.NotEqual(default, resolved.CardBackground);
    }

    [Fact]
    public void Resolve_ElectricBlue_IsLightExteriorWithBlueCards()
    {
        var resolved = ThemeService.Resolve(new AppSettings { ThemeId = ThemeIds.ElectricBlue });
        Assert.Equal(System.Windows.ThemeMode.Light, resolved.Mode);
        Assert.True(resolved.IsCustomPalette);
        // Exterior claro…
        Assert.True(ThemeService.RelativeLuminance(resolved.WindowBackground) > 0.7);
        // …y centro azul eléctrico (no blanco).
        Assert.True(resolved.CardBackground.B > resolved.CardBackground.R);
        Assert.True(resolved.CardBackground.B > 150);
        Assert.False(resolved.CardBackground.R > 240 && resolved.CardBackground.G > 240 && resolved.CardBackground.B > 240);
        // Títulos oscuros sobre el azul (el secundario blanco se deriva al aplicar la paleta).
        Assert.True(ThemeService.RelativeLuminance(resolved.TextPrimary) < 0.2);
        Assert.True(ThemeService.RelativeLuminance(resolved.WindowBackground) - ThemeService.RelativeLuminance(resolved.CardBackground) > 0.2);
    }

    [Fact]
    public void Resolve_MidnightBlue_IsDarkTheme()
    {
        var resolved = ThemeService.Resolve(new AppSettings { ThemeId = ThemeIds.MidnightBlue });
        Assert.Equal(System.Windows.ThemeMode.Dark, resolved.Mode);
        Assert.True(resolved.WindowBackground.R < 40);
    }

    [Fact]
    public void Resolve_CustomTheme_ById()
    {
        var custom = new ColorTheme
        {
            Id = "abc123",
            Name = "Mine",
            AccentHex = "#112233",
            IsDark = false
        };
        var resolved = ThemeService.Resolve(new AppSettings
        {
            ThemeId = custom.Id,
            CustomThemes = [custom]
        });
        Assert.Equal("abc123", resolved.Id);
        Assert.Equal(System.Windows.ThemeMode.Light, resolved.Mode);
        Assert.True(resolved.IsCustomPalette);
        Assert.Equal(0x11, resolved.Accent.R);
    }

    [Fact]
    public void Resolve_Unknown_FallsBackToSystem()
    {
        var resolved = ThemeService.Resolve(new AppSettings { ThemeId = "no-such-theme" });
        Assert.Equal(ThemeIds.System, resolved.Id);
        Assert.Equal(System.Windows.ThemeMode.System, resolved.Mode);
        Assert.False(resolved.IsCustomPalette);
    }

    [Fact]
    public void Resolve_ElectricOrange_IsLightExteriorWithVividOrangeCards()
    {
        var resolved = ThemeService.Resolve(new AppSettings { ThemeId = ThemeIds.ElectricOrange });
        Assert.True(resolved.IsCustomPalette);
        Assert.Equal(System.Windows.ThemeMode.Light, resolved.Mode);
        Assert.True(ThemeService.RelativeLuminance(resolved.WindowBackground) > 0.7);
        Assert.True(resolved.CardBackground.R > 200);
        Assert.True(resolved.CardBackground.R > resolved.CardBackground.G);
        Assert.True(resolved.CardBackground.R > resolved.CardBackground.B);
        Assert.True(ThemeService.RelativeLuminance(resolved.TextPrimary) < 0.2);
        Assert.NotEqual(default, resolved.RenewalChip);
        Assert.True(ThemeService.IsDarkSurface(resolved.RenewalChip));
    }

    [Fact]
    public void Resolve_ElectricBlue_HasDarkRenewalChip()
    {
        var resolved = ThemeService.Resolve(new AppSettings { ThemeId = ThemeIds.ElectricBlue });
        Assert.NotEqual(default, resolved.RenewalChip);
        Assert.True(ThemeService.IsDarkSurface(resolved.RenewalChip));
    }

    [Fact]
    public void IsDarkMode_FollowsThemeModeLightAndDark()
    {
        Assert.False(ThemeService.IsDarkMode(System.Windows.ThemeMode.Light));
        Assert.True(ThemeService.IsDarkMode(System.Windows.ThemeMode.Dark));
    }

    [Fact]
    public void Resolve_CustomTheme_UsesRenewalChipHex()
    {
        var custom = new ColorTheme
        {
            Id = "renewal-test",
            Name = "R",
            AccentHex = "#112233",
            IsDark = false,
            RenewalChipHex = "#9A3412"
        };
        var resolved = ThemeService.Resolve(new AppSettings
        {
            ThemeId = custom.Id,
            CustomThemes = [custom]
        });
        Assert.Equal(0x9A, resolved.RenewalChip.R);
        Assert.Equal(0x34, resolved.RenewalChip.G);
        Assert.Equal(0x12, resolved.RenewalChip.B);
    }

    [Theory]
    [InlineData(ThemeIds.MidnightBlue)]
    [InlineData(ThemeIds.Emerald)]
    [InlineData(ThemeIds.ElectricBlue)]
    [InlineData(ThemeIds.ElectricOrange)]
    [InlineData(ThemeIds.Amethyst)]
    public void Resolve_Preset_DaysBadgeTextContrastsWithBackground(string themeId)
    {
        var resolved = ThemeService.Resolve(new AppSettings { ThemeId = themeId });
        Assert.NotEqual(resolved.DaysBadge, resolved.DaysBadgeText);
        Assert.NotEqual(resolved.CriticalBadge, resolved.CriticalBadgeText);
        Assert.True(Math.Abs(ThemeService.RelativeLuminance(resolved.DaysBadge) - ThemeService.RelativeLuminance(resolved.DaysBadgeText)) > 0.3);
        Assert.True(Math.Abs(ThemeService.RelativeLuminance(resolved.CriticalBadge) - ThemeService.RelativeLuminance(resolved.CriticalBadgeText)) > 0.3);
    }

    [Fact]
    public void Resolve_CustomTheme_UsesDaysBadgeColors()
    {
        var custom = new ColorTheme
        {
            Id = "days-badge",
            Name = "D",
            AccentHex = "#112233",
            IsDark = false,
            DaysBadgeHex = "#9A3412",
            DaysBadgeTextHex = "#FFFFFF"
        };
        var resolved = ThemeService.Resolve(new AppSettings
        {
            ThemeId = custom.Id,
            CustomThemes = [custom]
        });
        Assert.Equal(0x9A, resolved.DaysBadge.R);
        Assert.Equal(0xFF, resolved.DaysBadgeText.R);
        Assert.Equal(0xFF, resolved.DaysBadgeText.G);
        Assert.Equal(0xFF, resolved.DaysBadgeText.B);
    }
}

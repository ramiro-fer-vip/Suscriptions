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
    public void Resolve_SystemLightDark_HaveNoAccentOverlay()
    {
        foreach (var id in new[] { ThemeIds.System, ThemeIds.Light, ThemeIds.Dark })
        {
            var resolved = ThemeService.Resolve(new AppSettings { ThemeId = id });
            Assert.Equal(id, resolved.Id);
            Assert.Null(resolved.Accent);
        }
    }

    [Fact]
    public void Resolve_Preset_UsesDarkModeAndAccent()
    {
        var resolved = ThemeService.Resolve(new AppSettings { ThemeId = ThemeIds.Emerald });
        Assert.Equal(ThemeIds.Emerald, resolved.Id);
        Assert.Equal(System.Windows.ThemeMode.Dark, resolved.Mode);
        Assert.NotNull(resolved.Accent);
        Assert.NotNull(resolved.WindowBackground);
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
        Assert.NotNull(resolved.Accent);
        Assert.Equal(0x11, resolved.Accent!.Value.R);
    }

    [Fact]
    public void Resolve_Unknown_FallsBackToSystem()
    {
        var resolved = ThemeService.Resolve(new AppSettings { ThemeId = "no-such-theme" });
        Assert.Equal(ThemeIds.System, resolved.Id);
        Assert.Equal(System.Windows.ThemeMode.System, resolved.Mode);
    }
}

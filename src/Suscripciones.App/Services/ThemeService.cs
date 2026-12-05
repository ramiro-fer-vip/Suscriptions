using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Suscripciones.Core.Models;

namespace Suscripciones.App.Services;

/// <summary>Definición resuelta lista para aplicar en WPF.</summary>
public sealed record ResolvedTheme(
    string Id,
    ThemeMode Mode,
    Color? Accent,
    Color? WindowBackground,
    Color? CardBackground,
    Color? LayerBackground);

/// <summary>
/// Aplica ThemeMode del sistema (claro/oscuro/automático) y overlays de color
/// para presets y temas personalizados.
/// </summary>
public static class ThemeService
{
    private const string OverlayMarker = "Suscripciones.ThemeOverlay";

    /// <summary>Presets de color de la aplicación (además de System / Light / Dark).</summary>
    public static IReadOnlyList<ColorTheme> Presets { get; } =
    [
        new ColorTheme
        {
            Id = ThemeIds.MidnightBlue,
            Name = "Midnight Blue",
            IsDark = true,
            AccentHex = "#5B8DEF",
            WindowBackgroundHex = "#0B1426",
            LayerBackgroundHex = "#111C30",
            CardBackgroundHex = "#152238"
        },
        new ColorTheme
        {
            Id = ThemeIds.Emerald,
            Name = "Emerald",
            IsDark = true,
            AccentHex = "#10B981",
            WindowBackgroundHex = "#0A1F18",
            LayerBackgroundHex = "#0F2A20",
            CardBackgroundHex = "#14352A"
        },
        new ColorTheme
        {
            Id = ThemeIds.ElectricBlue,
            Name = "Electric Blue",
            IsDark = true,
            AccentHex = "#00C2FF",
            WindowBackgroundHex = "#050E18",
            LayerBackgroundHex = "#0A1828",
            CardBackgroundHex = "#0F2236"
        },
        new ColorTheme
        {
            Id = ThemeIds.ElectricOrange,
            Name = "Electric Orange",
            IsDark = true,
            AccentHex = "#FF6A00",
            WindowBackgroundHex = "#1A0C06",
            LayerBackgroundHex = "#27140B",
            CardBackgroundHex = "#331A10"
        },
        new ColorTheme
        {
            Id = ThemeIds.Amethyst,
            Name = "Amethyst",
            IsDark = true,
            AccentHex = "#B24BF3",
            WindowBackgroundHex = "#140A1F",
            LayerBackgroundHex = "#1C102B",
            CardBackgroundHex = "#26163A"
        }
    ];

    public static ColorTheme? FindPreset(string id) =>
        Presets.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public static ResolvedTheme Resolve(AppSettings settings)
    {
        var id = string.IsNullOrWhiteSpace(settings.ThemeId) ? ThemeIds.System : settings.ThemeId.Trim();

        if (id.Equals(ThemeIds.System, StringComparison.OrdinalIgnoreCase))
            return new ResolvedTheme(ThemeIds.System, ThemeMode.System, null, null, null, null);
        if (id.Equals(ThemeIds.Light, StringComparison.OrdinalIgnoreCase))
            return new ResolvedTheme(ThemeIds.Light, ThemeMode.Light, null, null, null, null);
        if (id.Equals(ThemeIds.Dark, StringComparison.OrdinalIgnoreCase))
            return new ResolvedTheme(ThemeIds.Dark, ThemeMode.Dark, null, null, null, null);

        var preset = FindPreset(id);
        if (preset is not null)
            return FromDefinition(preset);

        var custom = settings.CustomThemes.FirstOrDefault(t => t.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (custom is not null)
            return FromDefinition(custom);

        return new ResolvedTheme(ThemeIds.System, ThemeMode.System, null, null, null, null);
    }

    public static void Apply(Application app, AppSettings settings)
    {
        var resolved = Resolve(settings);
        app.ThemeMode = resolved.Mode;

        var overlay = EnsureOverlay(app);
        overlay.Clear();

        if (resolved.Accent is { } accent)
            ApplyAccent(overlay, accent, resolved.Mode == ThemeMode.Dark);

        if (resolved.WindowBackground is { } win)
            SetBrush(overlay, "ApplicationPageBackgroundThemeBrush", win);
        if (resolved.LayerBackground is { } layer)
        {
            SetBrush(overlay, "LayerFillColorDefaultBrush", layer);
            SetBrush(overlay, "SolidBackgroundFillColorBaseBrush", resolved.WindowBackground ?? layer);
            SetBrush(overlay, "SolidBackgroundFillColorSecondaryBrush", layer);
        }
        if (resolved.CardBackground is { } card)
        {
            SetBrush(overlay, "CardBackgroundFillColorDefaultBrush", card);
            SetBrush(overlay, "ControlFillColorDefaultBrush", Mix(card, Colors.White, 0.06));
            SetBrush(overlay, "ControlFillColorSecondaryBrush", Mix(card, Colors.White, 0.10));
        }
    }

    private static ResolvedTheme FromDefinition(ColorTheme t)
    {
        var mode = t.IsDark ? ThemeMode.Dark : ThemeMode.Light;
        Color? accent = TryColor(t.AccentHex);
        Color? win = TryColor(t.WindowBackgroundHex);
        Color? card = TryColor(t.CardBackgroundHex);
        Color? layer = TryColor(t.LayerBackgroundHex);
        return new ResolvedTheme(t.Id, mode, accent, win, card, layer);
    }

    private static ResourceDictionary EnsureOverlay(Application app)
    {
        var merged = app.Resources.MergedDictionaries;
        foreach (var dict in merged)
        {
            if (dict.Contains(OverlayMarker)) return dict;
        }

        var overlay = new ResourceDictionary { [OverlayMarker] = true };
        merged.Add(overlay);
        return overlay;
    }

    private static void ApplyAccent(ResourceDictionary overlay, Color accent, bool darkBase)
    {
        var light1 = Mix(accent, Colors.White, 0.18);
        var light2 = Mix(accent, Colors.White, 0.32);
        var light3 = Mix(accent, Colors.White, 0.48);
        var dark1 = Mix(accent, Colors.Black, 0.18);
        var dark2 = Mix(accent, Colors.Black, 0.32);
        var softBg = Color.FromArgb(0x33, accent.R, accent.G, accent.B);

        // En modo oscuro Fluent usa tonos claros del acento; en claro, tonos oscuros.
        var fill = darkBase ? light2 : dark1;
        var text = darkBase ? light3 : dark2;

        SetBrush(overlay, "AccentFillColorDefaultBrush", fill);
        SetBrush(overlay, "AccentFillColorSecondaryBrush", fill, 0.9);
        SetBrush(overlay, "AccentFillColorTertiaryBrush", fill, 0.8);
        SetBrush(overlay, "AccentFillColorSelectedTextBackgroundBrush", accent);

        SetBrush(overlay, "AccentTextFillColorPrimaryBrush", text);
        SetBrush(overlay, "AccentTextFillColorSecondaryBrush", text);
        SetBrush(overlay, "AccentTextFillColorTertiaryBrush", light2);

        SetBrush(overlay, "SystemFillColorAttentionBrush", accent);
        SetBrush(overlay, "SystemFillColorAttentionBackgroundBrush", softBg);

        SetBrush(overlay, "TextOnAccentFillColorPrimaryBrush", Colors.White);
        SetBrush(overlay, "TextOnAccentFillColorSecondaryBrush", Color.FromArgb(0xE0, 255, 255, 255));
        SetBrush(overlay, "TextOnAccentFillColorSelectedTextBrush", Colors.White);
    }

    private static void SetBrush(ResourceDictionary dict, string key, Color color, double opacity = 1.0)
    {
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        dict[key] = brush;
    }

    private static Color? TryColor(string? hex)
    {
        if (!ColorHex.TryParse(hex, out var a, out var r, out var g, out var b)) return null;
        return Color.FromArgb(a, r, g, b);
    }

    private static Color Mix(Color from, Color to, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        byte Lerp(byte x, byte y) => (byte)Math.Round(x + (y - x) * amount);
        return Color.FromArgb(
            Lerp(from.A, to.A),
            Lerp(from.R, to.R),
            Lerp(from.G, to.G),
            Lerp(from.B, to.B));
    }
}

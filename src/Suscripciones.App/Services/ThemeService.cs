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
    bool IsCustomPalette,
    Color Accent,
    Color WindowBackground,
    Color LayerBackground,
    Color CardBackground,
    Color TextPrimary,
    Color RenewalChip,
    Color DaysBadge,
    Color DaysBadgeText,
    Color CriticalBadge,
    Color CriticalBadgeText);

/// <summary>
/// Aplica ThemeMode Fluent (Sistema / Claro / Oscuro) y, para presets o temas de usuario,
/// una paleta completa (fondos, textos, acentos, controles) para que todo el entorno sea legible.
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
            CardBackgroundHex = "#152238",
            TextPrimaryHex = "#F5F8FF",
            RenewalChipHex = "#0D9488",
            DaysBadgeHex = "#9A3412",
            DaysBadgeTextHex = "#FFFFFF",
            CriticalBadgeHex = "#9F1239",
            CriticalBadgeTextHex = "#FFFFFF"
        },
        new ColorTheme
        {
            Id = ThemeIds.Emerald,
            Name = "Emerald",
            IsDark = true,
            AccentHex = "#10B981",
            WindowBackgroundHex = "#0A1F18",
            LayerBackgroundHex = "#0F2A20",
            CardBackgroundHex = "#14352A",
            TextPrimaryHex = "#ECFDF5",
            RenewalChipHex = "#059669",
            DaysBadgeHex = "#9A3412",
            DaysBadgeTextHex = "#FFFFFF",
            CriticalBadgeHex = "#9F1239",
            CriticalBadgeTextHex = "#FFFFFF"
        },
        new ColorTheme
        {
            Id = ThemeIds.ElectricBlue,
            Name = "Electric Blue",
            // Exterior claro + tarjetas azul eléctrico; títulos oscuros, etiquetas blancas.
            IsDark = false,
            AccentHex = "#0369A1",
            WindowBackgroundHex = "#E0F2FE",
            LayerBackgroundHex = "#F0F9FF",
            CardBackgroundHex = "#0EA5E9",
            TextPrimaryHex = "#0F172A",
            RenewalChipHex = "#0F766E",
            DaysBadgeHex = "#9A3412",
            DaysBadgeTextHex = "#FFFFFF",
            CriticalBadgeHex = "#9F1239",
            CriticalBadgeTextHex = "#FFFFFF"
        },
        new ColorTheme
        {
            Id = ThemeIds.ElectricOrange,
            Name = "Electric Orange",
            // Exterior cálido claro + centro naranja vivo (pareja del azul eléctrico).
            IsDark = false,
            AccentHex = "#C2410C",
            WindowBackgroundHex = "#FFF7ED",
            LayerBackgroundHex = "#FFEDD5",
            CardBackgroundHex = "#FF6A00",
            TextPrimaryHex = "#1C1917",
            RenewalChipHex = "#9A3412",
            DaysBadgeHex = "#7F1D1D",
            DaysBadgeTextHex = "#FFFFFF",
            CriticalBadgeHex = "#881337",
            CriticalBadgeTextHex = "#FFFFFF"
        },
        new ColorTheme
        {
            Id = ThemeIds.Amethyst,
            Name = "Amethyst",
            IsDark = true,
            AccentHex = "#B24BF3",
            WindowBackgroundHex = "#140A1F",
            LayerBackgroundHex = "#1C102B",
            CardBackgroundHex = "#26163A",
            TextPrimaryHex = "#FAF5FF",
            RenewalChipHex = "#7C3AED",
            DaysBadgeHex = "#9A3412",
            DaysBadgeTextHex = "#FFFFFF",
            CriticalBadgeHex = "#9F1239",
            CriticalBadgeTextHex = "#FFFFFF"
        }
    ];

    public static ColorTheme? FindPreset(string id) =>
        Presets.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public static ResolvedTheme Resolve(AppSettings settings)
    {
        var id = string.IsNullOrWhiteSpace(settings.ThemeId) ? ThemeIds.System : settings.ThemeId.Trim();

        if (id.Equals(ThemeIds.System, StringComparison.OrdinalIgnoreCase))
            return SystemTheme(ThemeIds.System, ThemeMode.System);
        if (id.Equals(ThemeIds.Light, StringComparison.OrdinalIgnoreCase))
            return SystemTheme(ThemeIds.Light, ThemeMode.Light);
        if (id.Equals(ThemeIds.Dark, StringComparison.OrdinalIgnoreCase))
            return SystemTheme(ThemeIds.Dark, ThemeMode.Dark);

        var preset = FindPreset(id);
        if (preset is not null)
            return FromDefinition(preset);

        var custom = settings.CustomThemes.FirstOrDefault(t => t.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (custom is not null)
            return FromDefinition(custom);

        return SystemTheme(ThemeIds.System, ThemeMode.System);
    }

    public static void Apply(Application app, AppSettings settings)
    {
        var resolved = Resolve(settings);

        RemoveOverlays(app);

        foreach (Window window in app.Windows)
            window.ThemeMode = ThemeMode.None;

        ForceThemeMode(app, resolved.Mode);

        // Overlay al final de MergedDictionaries: gana a Themes/Styles.xaml.
        var overlay = new ResourceDictionary { [OverlayMarker] = true };
        ApplySwatchBorder(overlay, IsDarkMode(resolved.Mode));
        ApplyUrgencyBrushes(overlay, resolved);
        if (resolved.IsCustomPalette)
            ApplyFullPalette(overlay, resolved);
        app.Resources.MergedDictionaries.Add(overlay);
    }

    /// <summary>true si el tema activo es oscuro (Fluent Dark o System en modo oscuro).</summary>
    public static bool IsDarkMode(ThemeMode mode)
    {
        if (mode == ThemeMode.Dark) return true;
        if (mode == ThemeMode.Light) return false;
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            return value is int i && i == 0;
        }
        catch
        {
            return false;
        }
    }

    private static void ApplySwatchBorder(ResourceDictionary dict, bool darkTheme)
    {
        // Tema claro → borde negro; tema oscuro → borde blanco (contraste de la muestra).
        var color = darkTheme
            ? Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0xCC, 0x00, 0x00, 0x00);
        SetBrush(dict, "SuscripcionesThemeSwatchBorderBrush", color);
    }

    private static ResolvedTheme SystemTheme(string id, ThemeMode mode)
    {
        var dark = IsDarkMode(mode);
        var soonBg = dark ? Color.FromRgb(0x43, 0x35, 0x19) : Color.FromRgb(0xFF, 0xF4, 0xCE);
        var soonText = dark ? Color.FromRgb(0xFC, 0xE1, 0x00) : Color.FromRgb(0x8A, 0x61, 0x16);
        var critBg = dark ? Color.FromRgb(0x44, 0x27, 0x26) : Color.FromRgb(0xFD, 0xE7, 0xE9);
        var critText = dark ? Color.FromRgb(0xFF, 0x99, 0xA4) : Color.FromRgb(0xC4, 0x2B, 0x1C);
        return new(id, mode, IsCustomPalette: false, default, default, default, default, default, default,
            soonBg, soonText, critBg, critText);
    }

    private static ResolvedTheme FromDefinition(ColorTheme t)
    {
        var mode = t.IsDark ? ThemeMode.Dark : ThemeMode.Light;
        var accent = TryColor(t.AccentHex) ?? Color.FromRgb(0x00, 0x78, 0xD4);
        var win = TryColor(t.WindowBackgroundHex)
                  ?? (t.IsDark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF3, 0xF3, 0xF3));
        var layer = TryColor(t.LayerBackgroundHex) ?? Mix(win, t.IsDark ? Colors.White : Colors.Black, 0.06);
        var card = TryColor(t.CardBackgroundHex) ?? Mix(win, t.IsDark ? Colors.White : Colors.Black, 0.10);
        // Texto: explícito, o contraste frente a la tarjeta (superficie de lectura principal).
        var text = TryColor(t.TextPrimaryHex) ?? ContrastingText(card);
        var renewal = TryColor(t.RenewalChipHex)
                      ?? (t.IsDark ? Color.FromRgb(0x05, 0x96, 0x69) : Color.FromRgb(0x0F, 0x76, 0x6E));
        var daysBadge = TryColor(t.DaysBadgeHex) ?? Color.FromRgb(0x9A, 0x34, 0x12);
        var daysText = TryColor(t.DaysBadgeTextHex) ?? ContrastingText(daysBadge);
        var criticalBadge = TryColor(t.CriticalBadgeHex) ?? Color.FromRgb(0x9F, 0x12, 0x39);
        var criticalText = TryColor(t.CriticalBadgeTextHex) ?? ContrastingText(criticalBadge);
        return new ResolvedTheme(t.Id, mode, IsCustomPalette: true, accent, win, layer, card, text, renewal,
            daysBadge, daysText, criticalBadge, criticalText);
    }

    private static void ForceThemeMode(Application app, ThemeMode mode)
    {
        if (app.ThemeMode == mode)
            app.ThemeMode = ThemeMode.None;
        app.ThemeMode = mode;
    }

    private static void RemoveOverlays(Application app)
    {
        var merged = app.Resources.MergedDictionaries;
        for (var i = merged.Count - 1; i >= 0; i--)
        {
            if (merged[i].Contains(OverlayMarker))
                merged.RemoveAt(i);
        }
    }

    private static void ApplyFullPalette(ResourceDictionary overlay, ResolvedTheme theme)
    {
        var darkChrome = theme.Mode == ThemeMode.Dark;
        var win = theme.WindowBackground;
        var layer = theme.LayerBackground;
        var card = theme.CardBackground;
        var accent = theme.Accent;
        var textPrimary = theme.TextPrimary;
        var primaryIsLight = RelativeLuminance(textPrimary) > 0.55;
        // Tarjeta más oscura/saturada que el exterior (p. ej. Azul eléctrico):
        // títulos negros OK; etiquetas/iconos en blanco, no gris lavado.
        var cardDark = IsDarkSurface(card);
        var splitSurfaces = RelativeLuminance(win) - RelativeLuminance(card) > 0.2;
        Color textSecondary;
        Color textTertiary;
        Color textDisabled;
        if (splitSurfaces && !primaryIsLight)
        {
            textSecondary = Color.FromArgb(0xF2, 0xFF, 0xFF, 0xFF);
            textTertiary = Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF);
            textDisabled = Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF);
        }
        else if (primaryIsLight)
        {
            textSecondary = Color.FromArgb(0xC8, textPrimary.R, textPrimary.G, textPrimary.B);
            textTertiary = Color.FromArgb(0x96, textPrimary.R, textPrimary.G, textPrimary.B);
            textDisabled = Color.FromArgb(0x5C, textPrimary.R, textPrimary.G, textPrimary.B);
        }
        else
        {
            textSecondary = Mix(textPrimary, Colors.White, 0.25);
            textTertiary = Mix(textPrimary, Colors.White, 0.40);
            textDisabled = Color.FromArgb(0x5C, textPrimary.R, textPrimary.G, textPrimary.B);
        }

        // Trazos / sutiles según luminancia de la tarjeta (centro).
        var stroke = cardDark ? Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x28, 0x00, 0x00, 0x00);
        var subtle = cardDark ? Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x12, 0x00, 0x00, 0x00);
        var subtle2 = cardDark ? Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x18, 0x00, 0x00, 0x00);
        var subtle3 = cardDark ? Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x20, 0x00, 0x00, 0x00);
        var control = Mix(card, cardDark ? Colors.White : Colors.Black, 0.08);
        var control2 = Mix(card, cardDark ? Colors.White : Colors.Black, 0.12);
        var cardSecondary = Mix(card, cardDark ? Colors.White : Colors.Black, 0.06);

        var accentLight2 = Mix(accent, Colors.White, 0.32);
        var accentLight3 = Mix(accent, Colors.White, 0.48);
        var accentDark1 = Mix(accent, Colors.Black, 0.18);
        var accentFill = darkChrome ? accentLight2 : accentDark1;
        var accentText = darkChrome ? accentLight3 : Mix(accent, Colors.Black, 0.35);
        var accentSoft = Color.FromArgb(0x33, accent.R, accent.G, accent.B);

        SetBrush(overlay, "ApplicationBackgroundBrush", win);
        SetBrush(overlay, "ApplicationPageBackgroundThemeBrush", win);
        SetBrush(overlay, "SolidBackgroundFillColorBaseBrush", win);
        SetBrush(overlay, "SolidBackgroundFillColorSecondaryBrush", layer);
        SetBrush(overlay, "SolidBackgroundFillColorTertiaryBrush", card);
        SetBrush(overlay, "SolidBackgroundFillColorQuarternaryBrush", control);
        SetBrush(overlay, "LayerFillColorDefaultBrush", layer);
        SetBrush(overlay, "LayerOnAcrylicFillColorDefaultBrush", layer);
        SetBrush(overlay, "CardBackgroundFillColorDefaultBrush", card);
        SetBrush(overlay, "CardBackgroundFillColorSecondaryBrush", cardSecondary);
        SetBrush(overlay, "CardStrokeColorDefaultBrush", stroke);
        SetBrush(overlay, "CardStrokeColorDefaultSolidBrush", stroke);

        SetBrush(overlay, "ControlFillColorDefaultBrush", control);
        SetBrush(overlay, "ControlFillColorSecondaryBrush", control2);
        SetBrush(overlay, "ControlFillColorTertiaryBrush", Mix(card, cardDark ? Colors.White : Colors.Black, 0.16));
        SetBrush(overlay, "ControlFillColorInputActiveBrush", Mix(Colors.White, card, cardDark ? 0.85 : 0.15));
        SetBrush(overlay, "ControlStrokeColorDefaultBrush", stroke);
        SetBrush(overlay, "ControlStrokeColorSecondaryBrush", stroke);
        SetBrush(overlay, "ControlStrokeColorOnAccentDefaultBrush", Colors.Transparent);
        SetBrush(overlay, "SubtleFillColorSecondaryBrush", subtle2);
        SetBrush(overlay, "SubtleFillColorTertiaryBrush", subtle3);
        SetBrush(overlay, "SubtleFillColorDefaultBrush", subtle);
        SetBrush(overlay, "SmokeFillColorDefaultBrush", Color.FromArgb(0x4D, 0x00, 0x00, 0x00));
        SetBrush(overlay, "FocusStrokeColorOuterBrush", accentFill);

        SetBrush(overlay, "TextFillColorPrimaryBrush", textPrimary);
        SetBrush(overlay, "TextFillColorSecondaryBrush", textSecondary);
        SetBrush(overlay, "TextFillColorTertiaryBrush", textTertiary);
        SetBrush(overlay, "TextFillColorDisabledBrush", textDisabled);
        SetBrush(overlay, "TextFillColorInverseBrush", ContrastingText(textPrimary));

        SetBrush(overlay, "AccentFillColorDefaultBrush", accentFill);
        SetBrush(overlay, "AccentFillColorSecondaryBrush", accentFill, 0.9);
        SetBrush(overlay, "AccentFillColorTertiaryBrush", accentFill, 0.8);
        SetBrush(overlay, "AccentFillColorSelectedTextBackgroundBrush", accent);
        SetBrush(overlay, "AccentTextFillColorPrimaryBrush", accentText);
        SetBrush(overlay, "AccentTextFillColorSecondaryBrush", accentText);
        SetBrush(overlay, "AccentTextFillColorTertiaryBrush", accentLight2);
        SetBrush(overlay, "SystemFillColorAttentionBrush", accent);
        SetBrush(overlay, "SystemFillColorAttentionBackgroundBrush", accentSoft);
        SetBrush(overlay, "TextOnAccentFillColorPrimaryBrush", Colors.White);
        SetBrush(overlay, "TextOnAccentFillColorSecondaryBrush", Color.FromArgb(0xE0, 255, 255, 255));
        SetBrush(overlay, "TextOnAccentFillColorSelectedTextBrush", Colors.White);
        SetBrush(overlay, "TextOnAccentFillColorDisabledBrush", Color.FromArgb(0x5C, 255, 255, 255));

        // Etiqueta de renovación: fondo configurable + texto contrastado (evita mint + blanco).
        var renewal = theme.RenewalChip;
        var renewalText = ContrastingText(renewal);
        var renewalStopped = Mix(Color.FromRgb(0xB4, 0x53, 0x09), accent, 0.25);
        var renewalStoppedText = ContrastingText(renewalStopped);
        SetBrush(overlay, "SystemFillColorSuccessBrush", renewal);
        SetBrush(overlay, "SystemFillColorSuccessBackgroundBrush", renewal);
        SetBrush(overlay, "SystemFillColorCautionBrush", renewalStoppedText);
        SetBrush(overlay, "SystemFillColorCautionBackgroundBrush", renewalStopped);
        SetBrush(overlay, "SuscripcionesRenewalChipTextBrush", renewalText);
        SetBrush(overlay, "SuscripcionesRenewalStoppedChipTextBrush", renewalStoppedText);
        SetBrush(overlay, "SuscripcionesRenewalStoppedChipBackgroundBrush", renewalStopped);
        ApplyUrgencyBrushes(overlay, theme);
        // Misma regla que ApplySwatchBorder (claro→negro, oscuro→blanco).
        SetBrush(overlay, "SuscripcionesThemeSwatchBorderBrush",
            darkChrome ? Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0xCC, 0x00, 0x00, 0x00));
    }

    private static void ApplyUrgencyBrushes(ResourceDictionary dict, ResolvedTheme theme)
    {
        SetBrush(dict, "SuscripcionesUrgencySoonBackgroundBrush", theme.DaysBadge);
        SetBrush(dict, "SuscripcionesUrgencySoonTextBrush", theme.DaysBadgeText);
        SetBrush(dict, "SuscripcionesUrgencyCriticalBackgroundBrush", theme.CriticalBadge);
        SetBrush(dict, "SuscripcionesUrgencyCriticalTextBrush", theme.CriticalBadgeText);
    }

    private static void SetBrush(ResourceDictionary dict, string key, Color color, double opacity = 1.0)
    {
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        if (brush.CanFreeze) brush.Freeze();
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

    /// <summary>Luminancia relativa aproximada (0–1).</summary>
    public static double RelativeLuminance(Color c)
    {
        static double Lin(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    public static bool IsDarkSurface(Color c) => RelativeLuminance(c) < 0.45;

    public static Color ContrastingText(Color surface) =>
        IsDarkSurface(surface) ? Color.FromRgb(0xF8, 0xFA, 0xFC) : Color.FromRgb(0x0F, 0x17, 0x2A);
}

namespace Suscripciones.Core.Models;

/// <summary>Identificadores de temas predefinidos y del sistema.</summary>
public static class ThemeIds
{
    public const string System = "system";
    public const string Light = "light";
    public const string Dark = "dark";
    public const string MidnightBlue = "midnightBlue";
    public const string Emerald = "emerald";
    public const string ElectricBlue = "electricBlue";
    public const string ElectricOrange = "electricOrange";
    public const string Amethyst = "amethyst";

    public static readonly string[] BuiltIn =
    [
        System, Light, Dark,
        MidnightBlue, Emerald, ElectricBlue, ElectricOrange, Amethyst
    ];

    public static bool IsBuiltIn(string? id) =>
        !string.IsNullOrWhiteSpace(id) &&
        BuiltIn.Contains(id, StringComparer.OrdinalIgnoreCase);
}

/// <summary>Tema de color personalizado (o definición reutilizable de acento y superficies).</summary>
public sealed class ColorTheme
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Nombre mostrado (solo temas personalizados; los predefinidos usan localización).</summary>
    public string Name { get; set; } = "";

    /// <summary>Color de acento en #RRGGBB o #AARRGGBB.</summary>
    public string AccentHex { get; set; } = "#0078D4";

    /// <summary>true = base Fluent oscura; false = clara.</summary>
    public bool IsDark { get; set; } = true;

    /// <summary>Fondo exterior / ventana (#RRGGBB).</summary>
    public string? WindowBackgroundHex { get; set; }

    /// <summary>Capa / navegación (#RRGGBB).</summary>
    public string? LayerBackgroundHex { get; set; }

    /// <summary>Fondo de tarjetas / centro (#RRGGBB).</summary>
    public string? CardBackgroundHex { get; set; }

    /// <summary>Texto principal (#RRGGBB). Si falta, se elige por contraste con la tarjeta.</summary>
    public string? TextPrimaryHex { get; set; }

    /// <summary>Fondo de la etiqueta «Renovación automática» (#RRGGBB).</summary>
    public string? RenewalChipHex { get; set; }

    /// <summary>Fondo de la insignia de días / caducidad próxima (#RRGGBB).</summary>
    public string? DaysBadgeHex { get; set; }

    /// <summary>Texto de la insignia de días / caducidad próxima (#RRGGBB).</summary>
    public string? DaysBadgeTextHex { get; set; }

    /// <summary>Fondo de la insignia de hoy / caducado (#RRGGBB).</summary>
    public string? CriticalBadgeHex { get; set; }

    /// <summary>Texto de la insignia de hoy / caducado (#RRGGBB).</summary>
    public string? CriticalBadgeTextHex { get; set; }
}

/// <summary>Utilidades para parsear colores hexadecimales sin depender de WPF.</summary>
public static class ColorHex
{
    public static bool TryParse(string? hex, out byte a, out byte r, out byte g, out byte b)
    {
        a = 255; r = g = b = 0;
        if (string.IsNullOrWhiteSpace(hex)) return false;
        var s = hex.Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (s.Length is not (6 or 8)) return false;
        if (!uint.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out var value))
            return false;

        if (s.Length == 8)
        {
            a = (byte)((value >> 24) & 0xFF);
            r = (byte)((value >> 16) & 0xFF);
            g = (byte)((value >> 8) & 0xFF);
            b = (byte)(value & 0xFF);
        }
        else
        {
            r = (byte)((value >> 16) & 0xFF);
            g = (byte)((value >> 8) & 0xFF);
            b = (byte)(value & 0xFF);
        }
        return true;
    }

    public static string ToHex(byte r, byte g, byte b) =>
        $"#{r:X2}{g:X2}{b:X2}";

    public static string Normalize(string? hex, string fallback = "#0078D4") =>
        TryParse(hex, out _, out var r, out var g, out var b) ? ToHex(r, g, b) : fallback;
}

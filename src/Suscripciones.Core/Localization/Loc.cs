using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Suscripciones.Core.Localization;

/// <summary>Idioma disponible en la aplicación.</summary>
public sealed record LanguageInfo(string Code, string NativeName, string CultureName);

/// <summary>
/// Servicio de localización. Los textos viven en archivos JSON incrustados (Localization/Languages/*.json),
/// uno por idioma, con las mismas claves. Si falta una clave se usa inglés y después español.
/// </summary>
public static class Loc
{
    /// <summary>Valor de configuración que significa "detectar según el idioma de Windows".</summary>
    public const string Auto = "auto";

    public static readonly IReadOnlyList<LanguageInfo> Supported = new[]
    {
        new LanguageInfo("es", "Español", "es-ES"),
        new LanguageInfo("en", "English", "en-US"),
        new LanguageInfo("it", "Italiano", "it-IT"),
        new LanguageInfo("de", "Deutsch", "de-DE"),
        new LanguageInfo("fr", "Français", "fr-FR")
    };

    private static readonly CultureInfo SystemUi = CultureInfo.CurrentUICulture;
    private static readonly CultureInfo SystemRegional = CultureInfo.CurrentCulture;
    private static readonly Dictionary<string, IReadOnlyDictionary<string, string>> Tables = LoadTables();

    static Loc()
    {
        Language = Detect(SystemUi);
        Culture = CultureFor(Language);
    }

    /// <summary>Se dispara cuando cambia el idioma efectivo.</summary>
    public static event Action? LanguageChanged;

    /// <summary>Código del idioma activo (es, en, it, de, fr).</summary>
    public static string Language { get; private set; }

    /// <summary>Cultura usada para fechas y números.</summary>
    public static CultureInfo Culture { get; private set; }

    /// <summary>Idioma que corresponde al sistema operativo (o inglés si no está soportado).</summary>
    public static string DetectedLanguage => Detect(SystemUi);

    public static string Detect(CultureInfo culture)
    {
        var code = culture.TwoLetterISOLanguageName.ToLowerInvariant();
        return Supported.Any(l => l.Code == code) ? code : "en";
    }

    public static string NativeName(string code) =>
        Supported.FirstOrDefault(l => l.Code == code)?.NativeName ?? code;

    /// <summary>Aplica un idioma por código, o "auto" para detectarlo del sistema.</summary>
    public static void SetLanguage(string? setting)
    {
        var code = string.IsNullOrWhiteSpace(setting) || setting.Equals(Auto, StringComparison.OrdinalIgnoreCase)
            ? Detect(SystemUi)
            : Supported.Any(l => l.Code == setting.Trim().ToLowerInvariant()) ? setting.Trim().ToLowerInvariant() : Detect(SystemUi);

        var changed = code != Language;
        Language = code;
        Culture = CultureFor(code);
        if (changed) LanguageChanged?.Invoke();
    }

    public static string T(string key)
    {
        if (Tables.TryGetValue(Language, out var table) && table.TryGetValue(key, out var value)) return value;
        if (Tables.TryGetValue("en", out var en) && en.TryGetValue(key, out value)) return value;
        if (Tables.TryGetValue("es", out var es) && es.TryGetValue(key, out value)) return value;
        return key;
    }

    public static string T(string key, params object?[] args) => string.Format(Culture, T(key), args);

    /// <summary>Claves definidas en un idioma (para pruebas y diagnóstico).</summary>
    public static IReadOnlyDictionary<string, string> Table(string code) => Tables[code];

    private static CultureInfo CultureFor(string code)
    {
        // Si el idioma coincide con el del sistema se respeta la región del usuario (p. ej. es-EC, de-AT).
        if (SystemRegional.TwoLetterISOLanguageName.Equals(code, StringComparison.OrdinalIgnoreCase)
            && !SystemRegional.Equals(CultureInfo.InvariantCulture))
            return CultureInfo.ReadOnly(SystemRegional);

        var name = Supported.First(l => l.Code == code).CultureName;
        return CultureInfo.ReadOnly(new CultureInfo(name));
    }

    private static Dictionary<string, IReadOnlyDictionary<string, string>> LoadTables()
    {
        var assembly = typeof(Loc).Assembly;
        var result = new Dictionary<string, IReadOnlyDictionary<string, string>>();
        foreach (var language in Supported)
        {
            using var stream = assembly.GetManifestResourceStream($"lang.{language.Code}.json")
                               ?? throw new InvalidOperationException($"Falta el recurso de idioma '{language.Code}'.");
            var table = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
                        ?? throw new InvalidOperationException($"Recurso de idioma '{language.Code}' vacío.");
            result[language.Code] = table;
        }
        return result;
    }
}

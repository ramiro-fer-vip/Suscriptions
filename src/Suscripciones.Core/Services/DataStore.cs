using System.Text.Json;
using System.Text.Json.Serialization;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;

namespace Suscripciones.Core.Services;

/// <summary>Persistencia en JSON (archivo local) e imágenes de las suscripciones.</summary>
public sealed class DataStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] AllowedImageExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".ico" };

    private readonly object _gate = new();
    private readonly string _dataFile;

    public DataStore(string directory)
    {
        DataDirectory = directory;
        ImagesDirectory = Path.Combine(directory, "images");
        _dataFile = Path.Combine(directory, "data.json");
        Directory.CreateDirectory(ImagesDirectory);
    }

    public string DataDirectory { get; }
    public string ImagesDirectory { get; }

    /// <summary>
    /// Carpeta de datos: %LocalAppData%\Suscripciones, o la indicada en la variable de entorno
    /// SUSCRIPCIONES_DATA (útil para pruebas o para usar una carpeta sincronizada).
    /// </summary>
    public static string DefaultDirectory =>
        Environment.GetEnvironmentVariable("SUSCRIPCIONES_DATA") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Suscripciones");

    public AppData Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_dataFile)) return Normalize(new AppData());

            try
            {
                using var stream = File.OpenRead(_dataFile);
                var data = JsonSerializer.Deserialize<AppData>(stream, JsonOptions) ?? new AppData();
                return Normalize(data);
            }
            catch (JsonException)
            {
                // Archivo dañado: se conserva una copia y se empieza de cero.
                var backup = Path.Combine(DataDirectory, $"data.corrupto-{DateTime.Now:yyyyMMdd-HHmmss}.json");
                File.Move(_dataFile, backup, overwrite: true);
                return Normalize(new AppData());
            }
        }
    }

    public void Save(AppData data)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(DataDirectory);
            var tmp = _dataFile + ".tmp";
            using (var stream = File.Create(tmp))
                JsonSerializer.Serialize(stream, data, JsonOptions);

            if (File.Exists(_dataFile))
                File.Replace(tmp, _dataFile, _dataFile + ".bak");
            else
                File.Move(tmp, _dataFile);
        }
    }

    /// <summary>Copia profunda (vía JSON) para editar sin tocar el original hasta confirmar.</summary>
    public static T Clone<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, JsonOptions), JsonOptions)!;

    // --- Imágenes ---------------------------------------------------------------------------------

    /// <summary>Copia la imagen elegida a la carpeta de la app y devuelve el nombre del archivo guardado.</summary>
    public string ImportImage(string sourcePath)
    {
        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (!AllowedImageExtensions.Contains(ext))
            throw new InvalidOperationException(Loc.T("Err_ImageFormat"));

        Directory.CreateDirectory(ImagesDirectory);
        var name = $"{Guid.NewGuid():N}{ext}";
        File.Copy(sourcePath, Path.Combine(ImagesDirectory, name));
        return name;
    }

    public string? GetImagePath(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        var path = Path.Combine(ImagesDirectory, Path.GetFileName(fileName));
        return File.Exists(path) ? path : null;
    }

    public void DeleteImage(string? fileName)
    {
        var path = GetImagePath(fileName);
        if (path is null) return;
        try { File.Delete(path); } catch (IOException) { /* en uso: se ignora */ }
    }

    private static AppData Normalize(AppData data)
    {
        data.Settings ??= new AppSettings();
        data.Cards ??= new();
        data.Subscriptions ??= new();
        data.AlertLog ??= new();

        if (data.Settings.CardBrands is not { Count: > 0 })
            data.Settings.CardBrands = new List<string>(AppSettings.DefaultCardBrands);
        if (data.Settings.DefaultAlertDays < 0) data.Settings.DefaultAlertDays = 7;
        if (data.Settings.CardAlertDays < 0) data.Settings.CardAlertDays = 30;

        foreach (var s in data.Subscriptions)
        {
            s.Alert ??= new AlertSettings();
            s.Benefits ??= new();
            s.FiredAlerts ??= new();
            s.Links ??= new();
            s.PriceRules ??= new();
            s.AccountLogin ??= "";
            if (s.Kind == SubscriptionKind.Lifetime) s.HasSchedule = false;
            else if (s.Kind != SubscriptionKind.Lifetime && !s.HasSchedule && s.NextDueDate != default)
                s.HasSchedule = true;
        }
        foreach (var c in data.Cards) c.FiredAlerts ??= new();

        if (data.Version < 2) data.Version = 2;
        return data;
    }
}

using System.IO.Compression;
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

    // --- Exportar / importar -----------------------------------------------------------------------

    /// <summary>
    /// Exporta datos a <paramref name="path"/>.
    /// <c>.json</c>: solo el archivo de datos (mismo formato que data.json).
    /// <c>.zip</c>: data.json + carpeta images/ con las imágenes referenciadas.
    /// </summary>
    public void ExportBackup(AppData data, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var ext = Path.GetExtension(path).ToLowerInvariant();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);

        if (ext == ".zip")
        {
            ExportZip(data, path);
            return;
        }

        // Por defecto (y .json): JSON legible e intercambiable con data.json.
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, data, JsonOptions);
    }

    /// <summary>
    /// Importa desde <c>.json</c> o <c>.zip</c>. Sustituye las imágenes locales por las del respaldo
    /// cuando el archivo es un ZIP. Devuelve los datos normalizados (aún no guardados en disco).
    /// </summary>
    public AppData ImportBackup(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
            throw new FileNotFoundException(Loc.T("Err_ImportMissing"), path);

        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext == ".zip" ? ImportZip(path) : ImportJson(path);
    }

    private void ExportZip(AppData data, string zipPath)
    {
        var temp = Path.Combine(Path.GetTempPath(), "susc-export-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(temp);
            var imagesDir = Path.Combine(temp, "images");
            Directory.CreateDirectory(imagesDir);

            using (var stream = File.Create(Path.Combine(temp, "data.json")))
                JsonSerializer.Serialize(stream, data, JsonOptions);

            foreach (var name in ReferencedImages(data))
            {
                var source = GetImagePath(name);
                if (source is null) continue;
                File.Copy(source, Path.Combine(imagesDir, name), overwrite: true);
            }

            if (File.Exists(zipPath)) File.Delete(zipPath);
            ZipFile.CreateFromDirectory(temp, zipPath, CompressionLevel.Optimal, includeBaseDirectory: false);
        }
        finally
        {
            try { if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true); } catch (IOException) { }
        }
    }

    private AppData ImportJson(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<AppData>(stream, JsonOptions) ?? new AppData();
            return Normalize(data);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(Loc.T("Err_ImportInvalid"), ex);
        }
    }

    private AppData ImportZip(string zipPath)
    {
        var temp = Path.Combine(Path.GetTempPath(), "susc-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            ZipFile.ExtractToDirectory(zipPath, temp);
            var jsonPath = FindDataJson(temp)
                           ?? throw new InvalidOperationException(Loc.T("Err_ImportInvalid"));

            var data = ImportJson(jsonPath);
            var imagesSource = Path.Combine(Path.GetDirectoryName(jsonPath)!, "images");
            if (!Directory.Exists(imagesSource))
                imagesSource = Path.Combine(temp, "images");

            lock (_gate)
            {
                Directory.CreateDirectory(ImagesDirectory);
                if (Directory.Exists(imagesSource))
                {
                    foreach (var file in Directory.EnumerateFiles(imagesSource))
                    {
                        var name = Path.GetFileName(file);
                        if (string.IsNullOrEmpty(name)) continue;
                        File.Copy(file, Path.Combine(ImagesDirectory, name), overwrite: true);
                    }
                }
            }

            return data;
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidOperationException(Loc.T("Err_ImportInvalid"), ex);
        }
        finally
        {
            try { if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true); } catch (IOException) { }
        }
    }

    private static string? FindDataJson(string root)
    {
        var direct = Path.Combine(root, "data.json");
        if (File.Exists(direct)) return direct;
        return Directory.EnumerateFiles(root, "data.json", SearchOption.AllDirectories).FirstOrDefault()
               ?? Directory.EnumerateFiles(root, "*.json", SearchOption.TopDirectoryOnly).FirstOrDefault();
    }

    private static IEnumerable<string> ReferencedImages(AppData data) =>
        data.Subscriptions.Select(s => s.ImageFile)
            .Concat(data.Cards.Select(c => c.ImageFile))
            .Concat((data.Certificates ?? []).Select(c => c.ImageFile))
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => Path.GetFileName(f)!)
            .Distinct(StringComparer.OrdinalIgnoreCase);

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
        data.Certificates ??= new();
        data.Subscriptions ??= new();
        data.AlertLog ??= new();

        if (data.Settings.CardBrands is not { Count: > 0 })
            data.Settings.CardBrands = new List<string>(AppSettings.DefaultCardBrands);
        if (data.Settings.DefaultAlertDays < 0) data.Settings.DefaultAlertDays = 7;
        if (data.Settings.CardAlertDays < 0) data.Settings.CardAlertDays = 30;
        if (data.Settings.CertificateAlertDays < 0) data.Settings.CertificateAlertDays = 30;
        data.Settings.CustomThemes ??= new();
        if (string.IsNullOrWhiteSpace(data.Settings.ThemeId))
            data.Settings.ThemeId = ThemeIds.System;
        foreach (var t in data.Settings.CustomThemes)
        {
            if (string.IsNullOrWhiteSpace(t.Id)) t.Id = Guid.NewGuid().ToString("N");
            t.AccentHex = ColorHex.Normalize(t.AccentHex);
            if (!string.IsNullOrWhiteSpace(t.WindowBackgroundHex))
                t.WindowBackgroundHex = ColorHex.Normalize(t.WindowBackgroundHex);
            if (!string.IsNullOrWhiteSpace(t.CardBackgroundHex))
                t.CardBackgroundHex = ColorHex.Normalize(t.CardBackgroundHex);
            if (!string.IsNullOrWhiteSpace(t.LayerBackgroundHex))
                t.LayerBackgroundHex = ColorHex.Normalize(t.LayerBackgroundHex);
            if (!string.IsNullOrWhiteSpace(t.TextPrimaryHex))
                t.TextPrimaryHex = ColorHex.Normalize(t.TextPrimaryHex);
            if (!string.IsNullOrWhiteSpace(t.RenewalChipHex))
                t.RenewalChipHex = ColorHex.Normalize(t.RenewalChipHex);
            if (!string.IsNullOrWhiteSpace(t.DaysBadgeHex))
                t.DaysBadgeHex = ColorHex.Normalize(t.DaysBadgeHex);
            if (!string.IsNullOrWhiteSpace(t.DaysBadgeTextHex))
                t.DaysBadgeTextHex = ColorHex.Normalize(t.DaysBadgeTextHex);
            if (!string.IsNullOrWhiteSpace(t.CriticalBadgeHex))
                t.CriticalBadgeHex = ColorHex.Normalize(t.CriticalBadgeHex);
            if (!string.IsNullOrWhiteSpace(t.CriticalBadgeTextHex))
                t.CriticalBadgeTextHex = ColorHex.Normalize(t.CriticalBadgeTextHex);
        }

        foreach (var s in data.Subscriptions)
        {
            s.Alert ??= new AlertSettings();
            s.Benefits ??= new();
            s.FiredAlerts ??= new();
            s.Links ??= new();
            s.PriceRules ??= new();
            s.AccountLogin ??= "";
            PriceSchedule.MigrateLegacyRules(s);
            if (s.Kind == SubscriptionKind.Lifetime) s.HasSchedule = false;
            else if (s.Kind != SubscriptionKind.Lifetime && !s.HasSchedule && s.NextDueDate != default)
                s.HasSchedule = true;
        }
        foreach (var c in data.Cards)
        {
            c.FiredAlerts ??= new();
            c.StartAlertMessage ??= "";
            if (c.StartDate is { } start && c.StartAlertDate is null)
                c.StartAlertDate = start.AddMonths(PaymentCard.StartAlertMonths);
        }
        foreach (var cert in data.Certificates)
        {
            if (cert.Id == Guid.Empty) cert.Id = Guid.NewGuid();
            cert.FiredAlerts ??= new();
            cert.Name ??= "";
            cert.Issuer ??= "";
            cert.Notes ??= "";
        }

        if (data.Version < 4) data.Version = 4;
        return data;
    }
}

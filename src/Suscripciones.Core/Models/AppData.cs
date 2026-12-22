namespace Suscripciones.Core.Models;

public sealed class AppSettings
{
    /// <summary>Días de antelación por defecto para avisar de un vencimiento.</summary>
    public int DefaultAlertDays { get; set; } = 7;

    /// <summary>Hora del día a la que se muestran los avisos.</summary>
    public TimeOnly DefaultAlertTime { get; set; } = new(9, 0);

    /// <summary>Días de antelación por defecto para avisar de la caducidad de una tarjeta.</summary>
    public int CardAlertDays { get; set; } = 30;

    /// <summary>Días de antelación por defecto para avisar de la caducidad de un certificado.</summary>
    public int CertificateAlertDays { get; set; } = 30;

    public string DefaultCurrency { get; set; } = "USD";

    /// <summary>"auto" (idioma de Windows) o un código: es, en, it, de, fr.</summary>
    public string Language { get; set; } = "auto";

    /// <summary>
    /// Tema visual: <see cref="ThemeIds.System"/>, Light, Dark, un preset de color
    /// (Midnight Blue, Emerald, …) o el <see cref="ColorTheme.Id"/> de un tema personalizado.
    /// </summary>
    public string ThemeId { get; set; } = ThemeIds.System;

    /// <summary>Temas de color definidos por el usuario.</summary>
    public List<ColorTheme> CustomThemes { get; set; } = new();

    public bool StartWithWindows { get; set; } = true;

    /// <summary>Al cerrar la ventana, la app sigue ejecutándose en segundo plano (bandeja del sistema).</summary>
    public bool CloseToTray { get; set; } = true;

    public bool StartMinimized { get; set; } = true;

    /// <summary>Marcas de tarjeta disponibles. El usuario puede añadir más.</summary>
    public List<string> CardBrands { get; set; } = new(DefaultCardBrands);

    public static readonly string[] DefaultCardBrands = { "Visa", "Mastercard", "Diners", "American Express" };
}

public sealed class AlertLogEntry
{
    public DateTime Time { get; set; } = DateTime.Now;
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public bool IsCard { get; set; }
    public bool IsCertificate { get; set; }
}

/// <summary>Raíz del archivo de datos.</summary>
public sealed class AppData
{
    public int Version { get; set; } = 4;
    public AppSettings Settings { get; set; } = new();
    public List<PaymentCard> Cards { get; set; } = new();
    public List<Certificate> Certificates { get; set; } = new();
    public List<Subscription> Subscriptions { get; set; } = new();
    public List<AlertLogEntry> AlertLog { get; set; } = new();
}

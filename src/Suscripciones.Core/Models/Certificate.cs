namespace Suscripciones.Core.Models;

/// <summary>Certificado digital con fecha de caducidad e imagen opcional.</summary>
public sealed class Certificate
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Nombre o titular del certificado.</summary>
    public string Name { get; set; } = "";

    /// <summary>Emisor (opcional).</summary>
    public string Issuer { get; set; } = "";

    /// <summary>Fecha de caducidad.</summary>
    public DateOnly ExpiryDate { get; set; } = DateOnly.FromDateTime(DateTime.Today).AddYears(1);

    public bool AlertEnabled { get; set; } = true;

    /// <summary>Días de antelación. Si es null se usa el valor global de certificados.</summary>
    public int? AlertDaysBefore { get; set; }

    /// <summary>Claves de avisos ya emitidos.</summary>
    public List<string> FiredAlerts { get; set; } = new();

    /// <summary>Nombre del archivo de imagen en la carpeta de la app (opcional).</summary>
    public string? ImageFile { get; set; }

    public string Notes { get; set; } = "";

    public string DisplayName =>
        string.IsNullOrWhiteSpace(Issuer) ? Name : $"{Name} · {Issuer}";
}

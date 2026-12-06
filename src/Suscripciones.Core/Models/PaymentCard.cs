namespace Suscripciones.Core.Models;

/// <summary>Tarjeta con la que se pagan las suscripciones. Nunca se guarda el número completo.</summary>
public sealed class PaymentCard
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Marca (Visa, Mastercard, Diners, American Express u otra definida por el usuario).</summary>
    public string Brand { get; set; } = "Visa";

    /// <summary>Últimos 4 dígitos.</summary>
    public string Last4 { get; set; } = "";

    public string Bank { get; set; } = "";

    public CardKind Kind { get; set; } = CardKind.Credit;

    /// <summary>Mes de caducidad (1-12).</summary>
    public int ExpiryMonth { get; set; } = DateTime.Today.Month;

    /// <summary>Año de caducidad con 4 dígitos.</summary>
    public int ExpiryYear { get; set; } = DateTime.Today.Year + 3;

    public bool AlertEnabled { get; set; } = true;

    /// <summary>Días de antelación del aviso de caducidad. Si es null se usa el valor global.</summary>
    public int? AlertDaysBefore { get; set; }

    /// <summary>Claves de avisos ya emitidos (evita duplicados).</summary>
    public List<string> FiredAlerts { get; set; } = new();

    /// <summary>Nombre del archivo de imagen en la carpeta de la app (opcional).</summary>
    public string? ImageFile { get; set; }

    /// <summary>Una tarjeta caduca el último día del mes indicado.</summary>
    public DateOnly ExpiryDate
    {
        get
        {
            var month = Math.Clamp(ExpiryMonth, 1, 12);
            var year = Math.Clamp(ExpiryYear, 1, 9999);
            return new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        }
    }

    public string DisplayName => $"{Brand} •••• {Last4}" + (string.IsNullOrWhiteSpace(Bank) ? "" : $" · {Bank}");
}

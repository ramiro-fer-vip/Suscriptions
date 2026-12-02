using Suscripciones.Core.Services;

namespace Suscripciones.Core.Models;

/// <summary>Beneficio incluido en el plan: tokens, créditos o dinero.</summary>
public sealed class PlanBenefit
{
    public BenefitKind Kind { get; set; } = BenefitKind.Tokens;
    public decimal Amount { get; set; }

    /// <summary>Moneda (solo cuando <see cref="Kind"/> es dinero) o descripción libre para "Otro".</summary>
    public string Unit { get; set; } = "";

    /// <summary>Texto opcional, p. ej. "por mes".</summary>
    public string Note { get; set; } = "";
}

/// <summary>Sitio web asociado a la suscripción (puede haber varios).</summary>
public sealed class SubscriptionLink
{
    public string Label { get; set; } = "";
    public string Url { get; set; } = "";
}

/// <summary>
/// Promoción con fecha de inicio y duración. Al terminar se aplica de nuevo la tarifa/plan normales
/// (el efecto es solo mientras la promoción está vigente).
/// </summary>
public sealed class PriceRule
{
    public PriceRuleKind Kind { get; set; } = PriceRuleKind.DiscountPercent;

    /// <summary>Inicio de la promoción. Si es null se usa la fecha de contratación o el ancla.</summary>
    public DateOnly? StartDate { get; set; }

    /// <summary>Cantidad de la duración (p. ej. 3).</summary>
    public int DurationValue { get; set; } = 1;

    /// <summary>Unidad de la duración: días, semanas, meses o años.</summary>
    public IntervalUnit DurationUnit { get; set; } = IntervalUnit.Month;

    /// <summary>Porcentaje de descuento (0–100). Solo para <see cref="PriceRuleKind.DiscountPercent"/>.</summary>
    public decimal PercentOff { get; set; }

    /// <summary>Si el precio de la suscripción es el final o el actual (con descuento).</summary>
    public PriceAmountBasis PriceBasis { get; set; } = PriceAmountBasis.Regular;

    /// <summary>Cuándo empieza el tiempo gratis respecto al primer cobro.</summary>
    public FreeTimePhase FreePhase { get; set; } = FreeTimePhase.FromStart;

    /// <summary>
    /// Fecha desde la que se empieza a pagar (tiempo gratis). Si está definida, sustituye el fin
    /// calculado por duración.
    /// </summary>
    public DateOnly? PayFromDate { get; set; }

    /// <summary>Nombre del plan durante la promoción (Pro, Plus…).</summary>
    public string UpgradePlanName { get; set; } = "";

    /// <summary>Plan al terminar la promoción (p. ej. Basic). Si está vacío se usa <see cref="Subscription.PlanName"/>.</summary>
    public string AfterPlanName { get; set; } = "";

    /// <summary>Legado (periodos de cobro). Conservado para migrar datos antiguos.</summary>
    public int StartPeriod { get; set; } = 1;

    /// <summary>Legado (cantidad de periodos). Conservado para migrar datos antiguos.</summary>
    public int PeriodCount { get; set; } = 1;
}

/// <summary>Configuración de avisos propia de una suscripción.</summary>
public sealed class AlertSettings
{
    public bool Enabled { get; set; } = true;
    public AlertMode Mode { get; set; } = AlertMode.Default;

    /// <summary>Días de antelación cuando el modo es <see cref="AlertMode.DaysBefore"/>.</summary>
    public List<int> DaysBefore { get; set; } = new() { 7 };

    /// <summary>Fecha del aviso cuando el modo es <see cref="AlertMode.SpecificDate"/>.</summary>
    public DateOnly? SpecificDate { get; set; }

    /// <summary>Hora del aviso. Si es null se usa la hora global.</summary>
    public TimeOnly? TimeOfDay { get; set; }

    /// <summary>Avisar si cambia el monto o el método de pago respecto a lo registrado.</summary>
    public bool AlertOnPaymentChange { get; set; }
}

public sealed class Subscription
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Aplicación o sitio web al que se está suscrito (p. ej. ChatGPT, Netflix).</summary>
    public string ServiceName { get; set; } = "";

    /// <summary>Aplicación o sitio web a través del cual se contrató (p. ej. App Store, Google Play, web oficial).</summary>
    public string SubscribedVia { get; set; } = "";

    /// <summary>Usuario o correo usado en el sitio de la suscripción.</summary>
    public string AccountLogin { get; set; } = "";

    /// <summary>Sitios web asociados (se pueden abrir desde la lista).</summary>
    public List<SubscriptionLink> Links { get; set; } = new();

    /// <summary>Nombre del archivo de imagen dentro de la carpeta de imágenes de la app.</summary>
    public string? ImageFile { get; set; }

    // --- Plan ---
    /// <summary>Tipo de plan: Pro, Premium, Básico, etc.</summary>
    public string PlanName { get; set; } = "";

    /// <summary>Características del plan tal como se contrató originalmente.</summary>
    public string PlanFeatures { get; set; } = "";

    /// <summary>Tokens, créditos o dinero que incluye el plan.</summary>
    public List<PlanBenefit> Benefits { get; set; } = new();

    // --- Cobro ---
    /// <summary>Paid / Free / Lifetime / Undefined.</summary>
    public SubscriptionKind Kind { get; set; } = SubscriptionKind.Paid;

    public decimal Price { get; set; }
    public string Currency { get; set; } = "USD";

    public BillingCycle Cycle { get; set; } = BillingCycle.Monthly;

    /// <summary>Cada cuántas unidades se cobra cuando el ciclo es <see cref="BillingCycle.Custom"/>.</summary>
    public int CustomEvery { get; set; } = 1;
    public IntervalUnit CustomUnit { get; set; } = IntervalUnit.Month;

    /// <summary>Promociones: descuento %, tiempo gratis o mejora de plan.</summary>
    public List<PriceRule> PriceRules { get; set; } = new();

    /// <summary>Fecha en la que se contrató.</summary>
    public DateOnly? StartDate { get; set; }

    /// <summary>
    /// Próxima fecha relevante: renovación/pago (Paid/Free) o caducidad si la renovación está detenida.
    /// No aplica a Lifetime (HasSchedule = false).
    /// </summary>
    public DateOnly NextDueDate { get; set; } = DateOnly.FromDateTime(DateTime.Today).AddMonths(1);

    /// <summary>
    /// Fecha ancla desde la que se calculan todos los vencimientos. Permite que un cobro del día 31
    /// vuelva al 31 tras un mes corto en lugar de quedarse en el 28.
    /// </summary>
    public DateOnly AnchorDate { get; set; } = DateOnly.FromDateTime(DateTime.Today).AddMonths(1);

    /// <summary>false = Lifetime u otra suscripción sin calendario de pagos.</summary>
    public bool HasSchedule { get; set; } = true;

    public RenewalMode Renewal { get; set; } = RenewalMode.Automatic;

    /// <summary>Tarjeta con la que se paga (opcional; Free/Lifetime/Undefined pueden no tenerla).</summary>
    public Guid? CardId { get; set; }

    public AlertSettings Alert { get; set; } = new();

    /// <summary>Claves de avisos ya emitidos para el ciclo actual.</summary>
    public List<string> FiredAlerts { get; set; } = new();

    /// <summary>Último monto de pago registrado (para detectar cambios).</summary>
    public decimal? RecordedPaymentAmount { get; set; }

    public string? RecordedPaymentCurrency { get; set; }
    public Guid? RecordedCardId { get; set; }

    /// <summary>Fecha (día/mes/año) del último pago registrado.</summary>
    public DateOnly? RecordedPaymentDate { get; set; }

    public string Notes { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>true si hoy es renovación/pago (no un final) y hay calendario.</summary>
    public bool IsRenewalSchedule =>
        HasSchedule && Kind != SubscriptionKind.Lifetime && Renewal == RenewalMode.Automatic;

    public SubscriptionState GetState(DateOnly today)
    {
        if (!HasSchedule || Kind == SubscriptionKind.Lifetime) return SubscriptionState.Active;
        if (Renewal == RenewalMode.Automatic) return SubscriptionState.Active;
        return NextDueDate < today ? SubscriptionState.Expired : SubscriptionState.Ending;
    }

    /// <summary>
    /// Avanza el vencimiento de las suscripciones con renovación automática cuyo vencimiento ya pasó.
    /// Devuelve true si hubo cambios.
    /// </summary>
    public bool RollForward(DateOnly today)
    {
        if (!HasSchedule || Kind == SubscriptionKind.Lifetime) return false;
        if (Renewal != RenewalMode.Automatic || NextDueDate >= today) return false;

        var interval = BillingCalendar.GetInterval(this);
        var next = BillingCalendar.NextOnOrAfter(AnchorDate, interval, today);
        if (next == NextDueDate) return false;

        // Una fecha específica del ciclo anterior se convierte en una antelación relativa.
        if (Alert.Mode == AlertMode.SpecificDate && Alert.SpecificDate is { } specific)
        {
            var offset = Math.Max(0, NextDueDate.DayNumber - specific.DayNumber);
            Alert.Mode = AlertMode.DaysBefore;
            Alert.DaysBefore = new List<int> { offset };
            Alert.SpecificDate = null;
        }

        NextDueDate = next;
        FiredAlerts.Clear();
        return true;
    }
}

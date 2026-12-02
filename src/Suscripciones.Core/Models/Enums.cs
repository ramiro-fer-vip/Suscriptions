namespace Suscripciones.Core.Models;

/// <summary>Periodicidad de cobro de una suscripción.</summary>
public enum BillingCycle
{
    Weekly,
    Biweekly,
    Monthly,
    Bimonthly,
    Quarterly,
    Semiannual,
    Annual,
    Custom
}

/// <summary>Unidad de tiempo usada para periodicidades personalizadas.</summary>
public enum IntervalUnit
{
    Day,
    Week,
    Month,
    Year
}

/// <summary>Estado de renovación configurado por el usuario.</summary>
public enum RenewalMode
{
    /// <summary>La suscripción se renueva sola en cada vencimiento.</summary>
    Automatic,
    /// <summary>Se detuvo la renovación: termina en la fecha de vencimiento.</summary>
    Stopped
}

/// <summary>Cómo se calculan los días de aviso de una suscripción.</summary>
public enum AlertMode
{
    /// <summary>Usa los días definidos en la configuración global (7 por defecto).</summary>
    Default,
    /// <summary>Uno o varios avisos N días antes del vencimiento (p. ej. 7, 3, 1).</summary>
    DaysBefore,
    /// <summary>Un aviso en una fecha concreta anterior al vencimiento.</summary>
    SpecificDate
}

/// <summary>Tipo de beneficio incluido en el plan.</summary>
public enum BenefitKind
{
    Tokens,
    Credits,
    Money,
    Other
}

/// <summary>Tipo de tarjeta.</summary>
public enum CardKind
{
    Credit,
    Debit
}

/// <summary>Estado calculado de una suscripción respecto a una fecha.</summary>
public enum SubscriptionState
{
    /// <summary>Vigente y se renovará automáticamente.</summary>
    Active,
    /// <summary>Vigente, pero con la renovación detenida (terminará en el vencimiento).</summary>
    Ending,
    /// <summary>Renovación detenida y fecha de vencimiento ya pasada.</summary>
    Expired
}

/// <summary>Clasificación de cobro de la suscripción.</summary>
public enum SubscriptionKind
{
    /// <summary>Pago periódico (el valor por defecto al migrar datos antiguos).</summary>
    Paid,
    /// <summary>Gratuita (puede tener un periodo de prueba antes del primer pago).</summary>
    Free,
    /// <summary>Pago único sin caducidad ni renovaciones.</summary>
    Lifetime,
    /// <summary>Sin tipo de pago definido todavía.</summary>
    Undefined
}

/// <summary>Tipo de promoción o precio especial.</summary>
public enum PriceRuleKind
{
    /// <summary>Descuento porcentual durante un tiempo (días/semanas/meses/años).</summary>
    DiscountPercent = 0,
    /// <summary>Legado: un periodo de cobro saltado. Se migra a <see cref="FreeTime"/>.</summary>
    SkipPeriod = 1,
    /// <summary>Legado: N periodos de cobro gratis. Se migra a <see cref="FreeTime"/>.</summary>
    FreePeriods = 2,
    /// <summary>Tiempo gratis (días, semanas, meses o años); luego vuelve la tarifa normal.</summary>
    FreeTime = 3,
    /// <summary>Mejora temporal de plan (Pro, Plus…); al vencer vuelve el plan normal.</summary>
    PlanUpgrade = 4
}

/// <summary>Qué representa el precio guardado en la suscripción cuando hay descuento %.</summary>
public enum PriceAmountBasis
{
    /// <summary>El precio es el normal/final (sin descuento). El actual se calcula aplicando el %.</summary>
    Regular = 0,
    /// <summary>El precio es lo que se paga ahora (ya descontado). El final se calcula a partir del %.</summary>
    Current = 1
}

/// <summary>Cuándo aplica el tiempo gratis respecto al primer cobro.</summary>
public enum FreeTimePhase
{
    /// <summary>Gratis desde el inicio de la promo; después se empieza a pagar.</summary>
    FromStart = 0,
    /// <summary>Se paga el primer cobro completo y luego hay tiempo gratis.</summary>
    AfterFirstPayment = 1
}

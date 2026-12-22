using System.Globalization;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;

namespace Suscripciones.Core.Services;

public enum AlertSource
{
    Subscription,
    Card,
    Certificate
}

/// <summary>Candidato de la pantalla Atención.</summary>
public sealed record AttentionCandidate(
    Subscription? Sub,
    PaymentCard? Card,
    Certificate? Certificate,
    int Days,
    bool IsCardStart = false);

/// <summary>Aviso listo para mostrarse al usuario.</summary>
public sealed record AlertNotice(
    AlertSource Source,
    Guid OwnerId,
    string Title,
    string Message,
    IReadOnlyList<string> Keys);

/// <summary>
/// Lógica pura de avisos (sin UI): decide qué avisos corresponde mostrar en un momento dado.
/// Los textos se generan en el idioma activo (<see cref="Loc"/>).
/// </summary>
public static class AlertEngine
{
    /// <summary>Umbral de la pantalla Atención: días hasta el próximo pago/caducidad.</summary>
    public const int AttentionDays = 3;

    /// <summary>Días de antelación efectivos de una suscripción, ordenados de menor a mayor. Vacío si no hay avisos.</summary>
    public static IReadOnlyList<int> GetEffectiveOffsets(Subscription s, AppSettings settings)
    {
        if (!s.HasSchedule || s.Kind == SubscriptionKind.Lifetime) return Array.Empty<int>();
        if (!s.Alert.Enabled) return Array.Empty<int>();

        IEnumerable<int> offsets = s.Alert.Mode switch
        {
            AlertMode.DaysBefore => s.Alert.DaysBefore,
            AlertMode.SpecificDate => s.Alert.SpecificDate is { } d && d <= s.NextDueDate
                ? new[] { s.NextDueDate.DayNumber - d.DayNumber }
                : Array.Empty<int>(),
            _ => new[] { settings.DefaultAlertDays }
        };

        return offsets.Where(o => o >= 0).Distinct().OrderBy(o => o).ToList();
    }

    public static TimeOnly GetAlertTime(Subscription s, AppSettings settings) =>
        s.Alert.TimeOfDay ?? settings.DefaultAlertTime;

    public static string Key(DateOnly due, int offset) => $"{due:yyyyMMdd}:{offset}";

    /// <summary>Texto corto que describe cuándo avisa una suscripción.</summary>
    public static string Describe(Subscription s, AppSettings settings)
    {
        if (!s.HasSchedule || s.Kind == SubscriptionKind.Lifetime)
            return s.Alert.AlertOnPaymentChange ? Loc.T("Alert_PayChangeOnly") : Loc.T("Alert_NoSchedule");
        if (!s.Alert.Enabled)
            return s.Alert.AlertOnPaymentChange ? Loc.T("Alert_PayChangeOnly") : Loc.T("Alert_Disabled");

        var time = GetAlertTime(s, settings).ToString("HH:mm", CultureInfo.InvariantCulture);
        switch (s.Alert.Mode)
        {
            case AlertMode.SpecificDate when s.Alert.SpecificDate is { } d:
                return Loc.T("Alert_OnDate", d.ToString("d", Loc.Culture), time);
            case AlertMode.SpecificDate:
                return Loc.T("Alert_NoDate");
            default:
                var offsets = GetEffectiveOffsets(s, settings);
                if (offsets.Count == 0) return Loc.T("Alert_None");
                var text = string.Join(", ", offsets.Select(o =>
                    o == 0 ? Loc.T("Alert_OffsetSameDay")
                    : o == 1 ? Loc.T("Alert_OffsetOne")
                    : Loc.T("Alert_OffsetMany", o)));
                var baseText = Loc.T("Alert_Offsets", text, time);
                return s.Alert.AlertOnPaymentChange ? baseText + " · " + Loc.T("Alert_PayChangeAlso") : baseText;
        }
    }

    /// <summary>
    /// Devuelve los avisos pendientes en <paramref name="now"/>. No modifica los datos:
    /// después de mostrarlos hay que llamar a <see cref="MarkFired"/>.
    /// </summary>
    public static IReadOnlyList<AlertNotice> Collect(AppData data, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var notices = new List<AlertNotice>();

        foreach (var s in data.Subscriptions)
        {
            if (TryBuildPaymentChangeNotice(s, data, today, out var payChange))
                notices.Add(payChange);

            if (!s.HasSchedule || s.Kind == SubscriptionKind.Lifetime) continue;
            if (s.NextDueDate < today) continue;

            var time = GetAlertTime(s, data.Settings);
            var pending = new List<string>();
            foreach (var offset in GetEffectiveOffsets(s, data.Settings))
            {
                var key = Key(s.NextDueDate, offset);
                if (s.FiredAlerts.Contains(key)) continue;

                var alertAt = s.NextDueDate.AddDays(-offset).ToDateTime(time);
                if (now >= alertAt) pending.Add(key);
            }

            if (pending.Count > 0)
                notices.Add(BuildSubscriptionNotice(s, today, data, pending));

            if (s.Alert.Enabled)
                notices.AddRange(BuildPromoEndNotices(s, data, today, now));
        }

        foreach (var c in data.Cards)
        {
            if (c.AlertEnabled)
            {
                var expiry = c.ExpiryDate;
                if (expiry >= today)
                {
                    var offset = Math.Max(0, c.AlertDaysBefore ?? data.Settings.CardAlertDays);
                    var key = $"card:{expiry:yyyyMM}:{offset}";
                    if (!c.FiredAlerts.Contains(key))
                    {
                        var alertAt = expiry.AddDays(-offset).ToDateTime(data.Settings.DefaultAlertTime);
                        if (now >= alertAt)
                            notices.Add(BuildCardNotice(c, today, data, key));
                    }
                }
            }

            if (c.EffectiveStartAlertDate is { } startAlert)
            {
                var startKey = $"cardstart:{startAlert:yyyyMMdd}";
                if (!c.FiredAlerts.Contains(startKey))
                {
                    var startAt = startAlert.ToDateTime(data.Settings.DefaultAlertTime);
                    if (now >= startAt)
                        notices.Add(BuildCardStartNotice(c, today, startAlert, startKey));
                }
            }
        }

        foreach (var cert in data.Certificates)
        {
            if (!cert.AlertEnabled) continue;
            if (cert.ExpiryDate < today) continue;

            var offset = Math.Max(0, cert.AlertDaysBefore ?? data.Settings.CertificateAlertDays);
            var key = $"cert:{cert.ExpiryDate:yyyyMMdd}:{offset}";
            if (cert.FiredAlerts.Contains(key)) continue;

            var alertAt = cert.ExpiryDate.AddDays(-offset).ToDateTime(data.Settings.DefaultAlertTime);
            if (now < alertAt) continue;

            notices.Add(BuildCertificateNotice(cert, today, key));
        }

        return notices;
    }

    /// <summary>
    /// Suscripciones/tarjetas para la pantalla Atención: con avisos activos o a ≤3 días del pago/caducidad,
    /// aunque no se hayan configurado alertas.
    /// </summary>
    public static IReadOnlyList<AttentionCandidate> AttentionItems(AppData data, DateOnly today)
    {
        var list = new List<AttentionCandidate>();

        foreach (var s in data.Subscriptions)
        {
            if (!s.HasSchedule || s.Kind == SubscriptionKind.Lifetime) continue;
            if (s.GetState(today) == SubscriptionState.Expired) continue;
            var days = s.NextDueDate.DayNumber - today.DayNumber;
            if (days < 0) continue;
            var hasAlert = s.Alert.Enabled || s.Alert.AlertOnPaymentChange;
            var hasPromo = PriceSchedule.HasActivePromo(s, today);
            var promoEndingSoon = PriceSchedule.NextPromoEnd(s, today) is { } end
                                  && end.DayNumber - today.DayNumber <= AttentionDays;
            if (hasAlert || days <= AttentionDays || hasPromo || promoEndingSoon)
                list.Add(new AttentionCandidate(s, null, null, days));
        }

        foreach (var c in data.Cards)
        {
            var days = c.ExpiryDate.DayNumber - today.DayNumber;
            if (days >= 0 && (c.AlertEnabled || days <= AttentionDays))
                list.Add(new AttentionCandidate(null, c, null, days));

            if (c.EffectiveStartAlertDate is { } startAlert)
            {
                var startDays = startAlert.DayNumber - today.DayNumber;
                if (startDays >= 0 && startDays <= AttentionDays)
                    list.Add(new AttentionCandidate(null, c, null, startDays, IsCardStart: true));
            }
        }

        foreach (var cert in data.Certificates)
        {
            var days = cert.ExpiryDate.DayNumber - today.DayNumber;
            if (days < 0) continue;
            if (cert.AlertEnabled || days <= AttentionDays)
                list.Add(new AttentionCandidate(null, null, cert, days));
        }

        return list.OrderBy(x => x.Days).ToList();
    }

    /// <summary>Registra que un aviso ya se mostró y lo añade al historial.</summary>
    public static void MarkFired(AppData data, AlertNotice notice, DateTime now)
    {
        switch (notice.Source)
        {
            case AlertSource.Subscription:
                var sub = data.Subscriptions.FirstOrDefault(s => s.Id == notice.OwnerId);
                if (sub is not null)
                {
                    sub.FiredAlerts.AddRange(notice.Keys);
                    if (notice.Keys.Any(k => k.StartsWith("paychg:", StringComparison.Ordinal)))
                        RecordCurrentPayment(sub);
                }
                break;
            case AlertSource.Card:
                data.Cards.FirstOrDefault(c => c.Id == notice.OwnerId)?.FiredAlerts.AddRange(notice.Keys);
                break;
            case AlertSource.Certificate:
                data.Certificates.FirstOrDefault(c => c.Id == notice.OwnerId)?.FiredAlerts.AddRange(notice.Keys);
                break;
        }

        data.AlertLog.Insert(0, new AlertLogEntry
        {
            Time = now,
            Title = notice.Title,
            Message = notice.Message,
            IsCard = notice.Source == AlertSource.Card,
            IsCertificate = notice.Source == AlertSource.Certificate
        });
        if (data.AlertLog.Count > 100) data.AlertLog.RemoveRange(100, data.AlertLog.Count - 100);
    }

    /// <summary>Guarda el monto/tarjeta actuales como referencia para detectar cambios futuros.</summary>
    public static void RecordCurrentPayment(Subscription s, DateOnly? onDate = null)
    {
        s.RecordedPaymentAmount = s.Price;
        s.RecordedPaymentCurrency = s.Currency;
        s.RecordedCardId = s.CardId;
        s.RecordedPaymentDate = onDate ?? DateOnly.FromDateTime(DateTime.Today);
    }

    private static bool TryBuildPaymentChangeNotice(Subscription s, AppData data, DateOnly today, out AlertNotice notice)
    {
        notice = null!;
        if (!s.Alert.AlertOnPaymentChange) return false;
        if (s.RecordedPaymentAmount is null && s.RecordedCardId is null && s.RecordedPaymentDate is null)
        {
            // Primera vez: solo registrar, sin avisar.
            RecordCurrentPayment(s, today);
            return false;
        }

        var amountChanged = s.RecordedPaymentAmount is { } oldAmt
                            && (oldAmt != s.Price || !string.Equals(s.RecordedPaymentCurrency, s.Currency, StringComparison.OrdinalIgnoreCase));
        var methodChanged = s.RecordedCardId != s.CardId;
        if (!amountChanged && !methodChanged) return false;

        var key = $"paychg:{s.Price:0.##}:{s.Currency}:{s.CardId}";
        if (s.FiredAlerts.Contains(key)) return false;

        var name = string.IsNullOrWhiteSpace(s.PlanName) ? s.ServiceName : $"{s.ServiceName} {s.PlanName}";
        var parts = new List<string>();
        if (amountChanged)
            parts.Add(Loc.T("Notice_PayAmount", FormatMoney(s.RecordedPaymentAmount ?? 0, s.RecordedPaymentCurrency ?? s.Currency), FormatMoney(s.Price, s.Currency)));
        if (methodChanged)
        {
            string Label(Guid? id)
            {
                if (id is null) return Loc.T("Opt_NoCard");
                var c = data.Cards.FirstOrDefault(x => x.Id == id);
                return c is null ? Loc.T("Opt_NoCard") : $"{c.Brand} •••• {c.Last4}";
            }
            parts.Add(Loc.T("Notice_PayMethod", Label(s.RecordedCardId), Label(s.CardId)));
        }

        var when = s.RecordedPaymentDate is { } d
            ? Loc.T("Notice_PaySince", d.ToString("d", Loc.Culture))
            : "";
        notice = new AlertNotice(
            AlertSource.Subscription, s.Id,
            Loc.T("Notice_PayChangeTitle"),
            Loc.T("Notice_PayChangeMsg", name, string.Join(" ", parts), when).Trim(),
            new[] { key });
        return true;
    }

    private static string When(int days, string dateText) => days switch
    {
        0 => Loc.T("When_Today"),
        1 => Loc.T("When_Tomorrow"),
        _ => Loc.T("When_InDays", days, dateText)
    };

    private static AlertNotice BuildSubscriptionNotice(Subscription s, DateOnly today, AppData data, List<string> keys)
    {
        var days = s.NextDueDate.DayNumber - today.DayNumber;
        var when = When(days, s.NextDueDate.ToString("d", Loc.Culture));
        var plan = PriceSchedule.EffectivePlanName(s, today);
        var name = string.IsNullOrWhiteSpace(plan) ? s.ServiceName : $"{s.ServiceName} {plan}";
        var period = PriceSchedule.ForDue(s, s.NextDueDate);

        string message;
        string title;
        if (s.IsRenewalSchedule)
        {
            title = Loc.T("Notice_AutoTitle");
            if (period.Skipped)
                message = Loc.T("Notice_Skip", name, when);
            else if (period.Free || period.Amount <= 0)
                message = Loc.T("Notice_AutoNoPrice", name, when);
            else
                message = Loc.T("Notice_AutoPrice", name, when, FormatMoney(period.Amount, s.Currency));

            var card = data.Cards.FirstOrDefault(c => c.Id == s.CardId);
            if (card is not null && period.Amount > 0 && !period.Skipped)
                message += " " + Loc.T("Notice_CardSuffix", $"{card.Brand} •••• {card.Last4}");
        }
        else
        {
            title = Loc.T("Notice_EndTitle");
            message = Loc.T("Notice_End", name, when);
        }

        if (PriceSchedule.PromoPriceSummary(s, today) is { } promo)
            message += " " + promo;

        return new AlertNotice(AlertSource.Subscription, s.Id, title, message, keys);
    }

    /// <summary>Avisos de fin de promoción (nuevo precio / plan) según la antelación configurada.</summary>
    private static IEnumerable<AlertNotice> BuildPromoEndNotices(Subscription s, AppData data, DateOnly today, DateTime now)
    {
        var offsets = GetEffectiveOffsets(s, data.Settings);
        if (offsets.Count == 0) yield break;

        foreach (var promo in PriceSchedule.ActivePromos(s, today))
        {
            var end = promo.EndExclusive;
            if (end < today) continue;
            var pending = new List<string>();
            var time = GetAlertTime(s, data.Settings);
            foreach (var offset in offsets)
            {
                var key = $"promoend:{end:yyyyMMdd}:{offset}";
                if (s.FiredAlerts.Contains(key)) continue;
                var alertAt = end.AddDays(-offset).ToDateTime(time);
                if (now >= alertAt) pending.Add(key);
            }

            if (pending.Count == 0) continue;

            var plan = PriceSchedule.EffectivePlanName(s, today);
            var name = string.IsNullOrWhiteSpace(plan) ? s.ServiceName : $"{s.ServiceName} {plan}";
            var when = When(end.DayNumber - today.DayNumber, end.ToString("d", Loc.Culture));
            var summary = PriceSchedule.PromoPriceSummary(s, today) ?? PriceSchedule.DescribeRule(s, promo.Rule);
            yield return new AlertNotice(
                AlertSource.Subscription, s.Id,
                Loc.T("Notice_PromoEndTitle"),
                Loc.T("Notice_PromoEndMsg", name, when, summary),
                pending);
        }
    }

    private static AlertNotice BuildCardNotice(PaymentCard c, DateOnly today, AppData data, string key)
    {
        var expiry = c.ExpiryDate;
        var days = expiry.DayNumber - today.DayNumber;
        var when = When(days, expiry.ToString("MM/yyyy", CultureInfo.InvariantCulture));

        var users = data.Subscriptions
            .Where(s => s.CardId == c.Id && s.GetState(today) != SubscriptionState.Expired)
            .ToList();

        var cardText = $"{c.Brand} •••• {c.Last4}" + (string.IsNullOrWhiteSpace(c.Bank) ? "" : $" ({c.Bank})");
        var message = Loc.T("Notice_CardMsg", cardText, when);
        if (users.Count > 0)
        {
            var names = string.Join(", ", users.Take(3).Select(x => x.ServiceName)) + (users.Count > 3 ? "…" : "");
            message += " " + Loc.T("Notice_CardUsedBy", users.Count, names);
        }

        return new AlertNotice(AlertSource.Card, c.Id, Loc.T("Notice_CardTitle"), message, new[] { key });
    }

    private static AlertNotice BuildCardStartNotice(PaymentCard c, DateOnly today, DateOnly alertDate, string key)
    {
        var days = alertDate.DayNumber - today.DayNumber;
        var when = When(days, alertDate.ToString("d", Loc.Culture));
        var cardText = $"{c.Brand} •••• {c.Last4}" + (string.IsNullOrWhiteSpace(c.Bank) ? "" : $" ({c.Bank})");
        var message = string.IsNullOrWhiteSpace(c.StartAlertMessage)
            ? Loc.T("Notice_CardStartMsg", cardText, when)
            : c.StartAlertMessage.Trim();
        return new AlertNotice(AlertSource.Card, c.Id, Loc.T("Notice_CardStartTitle"), message, new[] { key });
    }

    private static AlertNotice BuildCertificateNotice(Certificate cert, DateOnly today, string key)
    {
        var days = cert.ExpiryDate.DayNumber - today.DayNumber;
        var when = When(days, cert.ExpiryDate.ToString("d", Loc.Culture));
        var name = string.IsNullOrWhiteSpace(cert.Issuer) ? cert.Name : $"{cert.Name} ({cert.Issuer})";
        return new AlertNotice(
            AlertSource.Certificate, cert.Id,
            Loc.T("Notice_CertTitle"),
            Loc.T("Notice_CertMsg", name, when),
            new[] { key });
    }

    public static string FormatMoney(decimal amount, string currency) =>
        $"{amount.ToString("N2", Loc.Culture)} {currency}".Trim();
}

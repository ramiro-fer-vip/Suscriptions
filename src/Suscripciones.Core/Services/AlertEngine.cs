using System.Globalization;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;

namespace Suscripciones.Core.Services;

public enum AlertSource
{
    Subscription,
    Card
}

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
    /// <summary>Días de antelación efectivos de una suscripción, ordenados de menor a mayor. Vacío si no hay avisos.</summary>
    public static IReadOnlyList<int> GetEffectiveOffsets(Subscription s, AppSettings settings)
    {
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
        if (!s.Alert.Enabled) return Loc.T("Alert_Disabled");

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
                return Loc.T("Alert_Offsets", text, time);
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
            if (s.NextDueDate < today) continue; // ya venció (si es automática se renueva antes de llegar aquí)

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
        }

        foreach (var c in data.Cards)
        {
            if (!c.AlertEnabled) continue;
            var expiry = c.ExpiryDate;
            if (expiry < today) continue;

            var offset = Math.Max(0, c.AlertDaysBefore ?? data.Settings.CardAlertDays);
            var key = $"card:{expiry:yyyyMM}:{offset}";
            if (c.FiredAlerts.Contains(key)) continue;

            var alertAt = expiry.AddDays(-offset).ToDateTime(data.Settings.DefaultAlertTime);
            if (now < alertAt) continue;

            notices.Add(BuildCardNotice(c, today, data, key));
        }

        return notices;
    }

    /// <summary>Registra que un aviso ya se mostró y lo añade al historial.</summary>
    public static void MarkFired(AppData data, AlertNotice notice, DateTime now)
    {
        switch (notice.Source)
        {
            case AlertSource.Subscription:
                data.Subscriptions.FirstOrDefault(s => s.Id == notice.OwnerId)?.FiredAlerts.AddRange(notice.Keys);
                break;
            case AlertSource.Card:
                data.Cards.FirstOrDefault(c => c.Id == notice.OwnerId)?.FiredAlerts.AddRange(notice.Keys);
                break;
        }

        data.AlertLog.Insert(0, new AlertLogEntry
        {
            Time = now,
            Title = notice.Title,
            Message = notice.Message,
            IsCard = notice.Source == AlertSource.Card
        });
        if (data.AlertLog.Count > 100) data.AlertLog.RemoveRange(100, data.AlertLog.Count - 100);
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

        var name = string.IsNullOrWhiteSpace(s.PlanName) ? s.ServiceName : $"{s.ServiceName} {s.PlanName}";
        string message;
        if (s.Renewal == RenewalMode.Automatic)
        {
            message = s.Price > 0
                ? Loc.T("Notice_AutoPrice", name, when, FormatMoney(s.Price, s.Currency))
                : Loc.T("Notice_AutoNoPrice", name, when);

            var card = data.Cards.FirstOrDefault(c => c.Id == s.CardId);
            if (card is not null) message += " " + Loc.T("Notice_CardSuffix", $"{card.Brand} •••• {card.Last4}");
        }
        else
        {
            message = Loc.T("Notice_End", name, when);
        }

        var title = Loc.T(s.Renewal == RenewalMode.Automatic ? "Notice_AutoTitle" : "Notice_EndTitle");
        return new AlertNotice(AlertSource.Subscription, s.Id, title, message, keys);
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

    public static string FormatMoney(decimal amount, string currency) =>
        $"{amount.ToString("N2", Loc.Culture)} {currency}".Trim();
}

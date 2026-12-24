// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Globalization;
using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Entities;

namespace SubscriptionManager.API.Calendar;

/// <summary>
/// Spec 11.3 (Fase 5, mini-fase B) — one VEVENT block per event kind the calendar can show: a
/// future charge, or one of <see cref="UpcomingEventCalculator"/>'s four kinds (cancellation
/// deadline, promo end, trial end, commitment end). Both builders take already-computed dates
/// and amounts — from <see cref="RecurringExpenseOccurrences"/>/<see cref="EstimatedChargeCalculator"/>
/// and <see cref="UpcomingEventCalculator"/> respectively — and never recompute any date math
/// themselves. Each method returns its VEVENT as raw, escaped-but-not-yet-folded content lines,
/// from <c>BEGIN:VEVENT</c> to <c>END:VEVENT</c>; folding every line to 75 octets and joining
/// the whole document with CRLF is mini-fase C's job, not this one's.
/// </summary>
public static class IcsEventBuilder
{
    /// <summary>
    /// Spec 11.3's charge event: "Cobro: Netflix · 14,99 €", with "≈" right before the amount
    /// when <paramref name="charge"/> is an estimate. A day-long event on
    /// <paramref name="chargeDate"/>, with an alarm only if <paramref name="expense"/> has
    /// <see cref="RecurringExpense.RemindBeforeCharge"/>.
    /// </summary>
    public static IReadOnlyList<string> BuildCharge(RecurringExpense expense, DateOnly chargeDate, EstimatedCharge charge, int reminderDaysBefore, int reminderHour, DateTimeOffset generatedAt)
    {
        var amountText = (charge.IsEstimate ? "≈" : "") + FormatAmount(charge.Amount);
        var summary = $"Cobro: {expense.Name} · {amountText}";

        return BuildEvent(
            uid: $"{expense.Id}-charge-{chargeDate:yyyyMMdd}",
            date: chargeDate,
            summary: summary,
            description: null,
            hasAlarm: expense.RemindBeforeCharge,
            reminderDaysBefore: reminderDaysBefore,
            reminderHour: reminderHour,
            generatedAt: generatedAt);
    }

    /// <summary>
    /// Spec 11.3's other four event kinds, all driven by one already-computed
    /// <see cref="UpcomingEvent"/>. Only the cancellation deadline gets a DESCRIPTION — the
    /// spec gives exact wording for that one alone ("Si no quieres renovar..."), and none for
    /// the other three, so they stay SUMMARY-only rather than inventing text the spec never asked for.
    /// </summary>
    public static IReadOnlyList<string> BuildUpcomingEvent(UpcomingEvent upcomingEvent, bool remindBeforeDeadline, int reminderDaysBefore, int reminderHour, DateTimeOffset generatedAt)
    {
        var (slug, summary, description) = upcomingEvent.Type switch
        {
            UpcomingEventType.CancellationDeadline => (
                "deadline",
                $"Fecha límite de baja: {upcomingEvent.ExpenseName}",
                $"Si no quieres renovar, avisa antes de esta fecha. Renovación: {upcomingEvent.RenewalDate:dd/MM/yyyy}."),
            UpcomingEventType.PromoEnd => ("promo-end", $"Fin de la promoción: {upcomingEvent.ExpenseName}", (string?)null),
            UpcomingEventType.TrialEnd => ("trial-end", $"Fin de la prueba gratuita: {upcomingEvent.ExpenseName}", (string?)null),
            UpcomingEventType.CommitmentEnd => ("commitment-end", $"Fin de la permanencia: {upcomingEvent.ExpenseName}", (string?)null),
            _ => throw new ArgumentOutOfRangeException(nameof(upcomingEvent), upcomingEvent.Type, "Tipo de evento no soportado.")
        };

        return BuildEvent(
            uid: $"{upcomingEvent.ExpenseId}-{slug}-{upcomingEvent.Date:yyyyMMdd}",
            date: upcomingEvent.Date,
            summary: summary,
            description: description,
            hasAlarm: remindBeforeDeadline,
            reminderDaysBefore: reminderDaysBefore,
            reminderHour: reminderHour,
            generatedAt: generatedAt);
    }

    private static IReadOnlyList<string> BuildEvent(string uid, DateOnly date, string summary, string? description, bool hasAlarm, int reminderDaysBefore, int reminderHour, DateTimeOffset generatedAt)
    {
        var lines = new List<string>
        {
            "BEGIN:VEVENT",
            $"UID:{uid}@subscription-manager",
            $"DTSTAMP:{generatedAt.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}",
            $"DTSTART;VALUE=DATE:{date:yyyyMMdd}",
            $"DTEND;VALUE=DATE:{date.AddDays(1):yyyyMMdd}",
            $"SUMMARY:{IcsFormatting.Escape(summary)}"
        };

        if (description is not null)
        {
            lines.Add($"DESCRIPTION:{IcsFormatting.Escape(description)}");
        }

        if (hasAlarm)
        {
            lines.Add("BEGIN:VALARM");
            lines.Add("ACTION:DISPLAY");
            lines.Add($"TRIGGER:{BuildTrigger(reminderDaysBefore, reminderHour)}");
            // RFC 5545 requires a DESCRIPTION on every DISPLAY alarm; the event's own SUMMARY
            // already says everything the spec wants the user to see, so it's reused as-is.
            lines.Add($"DESCRIPTION:{IcsFormatting.Escape(summary)}");
            lines.Add("END:VALARM");
        }

        lines.Add("END:VEVENT");

        return lines;
    }

    /// <summary>
    /// Spec 11.3: "el disparador es relativo al inicio del dia del evento: aviso a las 9:00 de
    /// 7 dias antes -> TRIGGER:-P6DT15H". The event's own day starts at midnight, so the
    /// alarm's offset from it is <c>reminderDaysBefore</c> days minus <c>reminderHour</c>
    /// hours, not <c>reminderDaysBefore</c> flat days — <c>AppSettings</c>'s validated ranges
    /// (1-30 days, 0-23 hours) keep this always positive, so there's no need to guard a
    /// zero-or-negative trigger here.
    /// </summary>
    private static string BuildTrigger(int reminderDaysBefore, int reminderHour)
    {
        var totalMinutesBefore = (reminderDaysBefore * 24 * 60) - (reminderHour * 60);
        var days = totalMinutesBefore / (24 * 60);
        var hours = totalMinutesBefore % (24 * 60) / 60;

        var daysPart = days > 0 ? $"{days}D" : "";
        var hoursPart = hours > 0 ? $"T{hours}H" : "";

        return $"-P{daysPart}{hoursPart}";
    }

    private static string FormatAmount(decimal amount) =>
        amount.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " €";
}

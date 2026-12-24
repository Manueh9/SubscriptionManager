// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Entities;

namespace SubscriptionManager.API.Calendar;

/// <summary>
/// Spec 11.3 (Fase 5, mini-fase C) — the whole <c>.ics</c> document: fixed header, one VEVENT
/// per future charge and per <see cref="UpcomingEventCalculator"/> event within a 12-month
/// window, and footer. One method serves both endpoints mini-fase D exposes — "calendario
/// completo" and "solo los eventos de un gasto" are just a list of many expenses or a list of
/// one; the assembly itself doesn't know or care which.
/// </summary>
public static class IcsCalendarBuilder
{
    // "Ventana: de hoy a hoy + 12 meses" — a calendar-month jump (DateOnly.AddMonths), not a
    // fixed day count, so "12 meses" means the same thing regardless of which months it spans.
    private const int WindowMonths = 12;

    public static string Build(IReadOnlyList<RecurringExpense> expenses, ILookup<int, ChargeRecord> chargesByExpense, DateOnly today, int reminderDaysBefore, int reminderHour, DateTimeOffset generatedAt)
    {
        var horizon = today.AddMonths(WindowMonths);

        var lines = new List<string>
        {
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//Subscription Manager//ES",
            "CALSCALE:GREGORIAN",
            "METHOD:PUBLISH",
            "X-WR-CALNAME:Subscription Manager"
        };

        foreach (var expense in expenses)
        {
            var charges = chargesByExpense[expense.Id].ToList();

            // RecurringExpenseOccurrences already yields nothing for a Paused/Cancelled/
            // incomplete expense, so there's no status check to repeat here.
            foreach (var chargeDate in RecurringExpenseOccurrences.FutureOccurrences(expense, today).TakeWhile(date => date <= horizon))
            {
                var estimatedCharge = EstimatedChargeCalculator.Calculate(expense, chargeDate, charges);
                lines.AddRange(IcsEventBuilder.BuildCharge(expense, chargeDate, estimatedCharge, reminderDaysBefore, reminderHour, generatedAt));
            }

            foreach (var upcomingEvent in UpcomingEventCalculator.Calculate(expense, today, charges, horizon))
            {
                lines.AddRange(IcsEventBuilder.BuildUpcomingEvent(upcomingEvent, expense.RemindBeforeDeadline, reminderDaysBefore, reminderHour, generatedAt));
            }
        }

        lines.Add("END:VCALENDAR");

        // Every line — header, every VEVENT's, footer alike — gets folded the same way; CRLF
        // joins them, plus one final CRLF so the very last line is terminated too.
        return string.Join("\r\n", lines.Select(IcsFormatting.FoldLine)) + "\r\n";
    }
}

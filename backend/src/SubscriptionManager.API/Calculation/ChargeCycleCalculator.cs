// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// Spec 5.1 — charge occurrence dates, pure calculation (no EF Core, no DI; "today" is a
/// plain parameter so it's trivially testable, same pattern as the old
/// Subscription.GetNextRenewalDate). Charges are generated from AnchorDate using
/// AnchorDate + k × (interval), for any integer k, always recomputed from the anchor itself
/// — never cumulatively from the previous occurrence — so a month/day-31 or Feb 29 clip
/// never compounds across cycles (same bug class already fixed once for Subscription).
/// </summary>
public static class ChargeCycleCalculator
{
    /// <summary>
    /// The previous/next charge around "today", for the card's day ring. Only the
    /// ActiveMonths filter applies here (spec 5.1 says so explicitly) — NOT StartDate,
    /// EndDate or TrialEndDate, unlike every other use of the occurrence series elsewhere
    /// in the spec. Returns null for a Paused/Cancelled/incomplete expense (spec 5.1: "no
    /// tienen cobros previstos"), or one with no AnchorDate.
    /// </summary>
    public static ChargeCycle? Calculate(RecurringExpense expense, DateOnly today)
    {
        if (expense.Status != ExpenseStatus.Active || expense.IsIncomplete || expense.AnchorDate is null)
        {
            return null;
        }

        var anchor = expense.AnchorDate.Value;
        var unit = expense.IntervalUnit;
        var count = expense.IntervalCount;

        var nextK = OccurrenceMath.CeilingK(anchor, unit, count, today);
        var next = OccurrenceMath.OccurrenceAt(anchor, unit, count, nextK);
        var previous = OccurrenceMath.OccurrenceAt(anchor, unit, count, nextK - 1);

        if (expense.ActiveMonths is { } activeMonths)
        {
            next = OccurrenceMath.FirstActiveOccurrence(anchor, unit, count, nextK, step: 1, activeMonths);
            previous = OccurrenceMath.FirstActiveOccurrence(anchor, unit, count, nextK - 1, step: -1, activeMonths);
        }

        var daysUntilNextCharge = next.DayNumber - today.DayNumber;
        var cycleDays = next.DayNumber - previous.DayNumber;
        var cycleProgress = Math.Max(0.04m, 1m - ((decimal)daysUntilNextCharge / cycleDays));

        return new ChargeCycle(previous, next, daysUntilNextCharge, cycleDays, cycleProgress);
    }
}

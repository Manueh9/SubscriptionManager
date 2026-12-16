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

        var nextK = CeilingK(anchor, unit, count, today);
        var next = OccurrenceAt(anchor, unit, count, nextK);
        var previous = OccurrenceAt(anchor, unit, count, nextK - 1);

        if (expense.ActiveMonths is { } activeMonths)
        {
            next = FirstActiveOccurrence(anchor, unit, count, nextK, step: 1, activeMonths);
            previous = FirstActiveOccurrence(anchor, unit, count, nextK - 1, step: -1, activeMonths);
        }

        var daysUntilNextCharge = next.DayNumber - today.DayNumber;
        var cycleDays = next.DayNumber - previous.DayNumber;
        var cycleProgress = Math.Max(0.04m, 1m - ((decimal)daysUntilNextCharge / cycleDays));

        return new ChargeCycle(previous, next, daysUntilNextCharge, cycleDays, cycleProgress);
    }

    private static DateOnly OccurrenceAt(DateOnly anchor, IntervalUnit unit, int count, int k) => unit switch
    {
        IntervalUnit.Day => anchor.AddDays(k * count),
        IntervalUnit.Week => anchor.AddDays(k * count * 7),
        IntervalUnit.Month => anchor.AddMonths(k * count),
        IntervalUnit.Year => anchor.AddYears(k * count),
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unidad de intervalo no soportada.")
    };

    // Smallest k with OccurrenceAt(k) >= today. The division below is only a fast starting
    // estimate (days/weeks: exact; months/years: approximate, because AddMonths/AddYears
    // clip at month-end or Feb 29 — e.g. Jan 31 -> Feb 28 is "less than a full month" in day
    // terms). The two correction loops below always land on the exact answer regardless,
    // usually after 0-1 steps.
    private static int CeilingK(DateOnly anchor, IntervalUnit unit, int count, DateOnly today)
    {
        var k = unit switch
        {
            IntervalUnit.Day => FloorDiv(today.DayNumber - anchor.DayNumber, count),
            IntervalUnit.Week => FloorDiv(today.DayNumber - anchor.DayNumber, count * 7),
            IntervalUnit.Month => FloorDiv(((today.Year - anchor.Year) * 12) + today.Month - anchor.Month, count),
            IntervalUnit.Year => FloorDiv(today.Year - anchor.Year, count),
            _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unidad de intervalo no soportada.")
        };

        while (OccurrenceAt(anchor, unit, count, k) < today)
        {
            k++;
        }

        while (OccurrenceAt(anchor, unit, count, k - 1) >= today)
        {
            k--;
        }

        return k;
    }

    private static int FloorDiv(int dividend, int divisor) => (int)Math.Floor((double)dividend / divisor);

    // Walks outward (step = +1 or -1) from startK until the occurrence's month is one of
    // ActiveMonths' 12 bits (bit 0 = January). Always terminates: RecurringExpense's own
    // validation guarantees at least one bit set.
    private static DateOnly FirstActiveOccurrence(DateOnly anchor, IntervalUnit unit, int count, int startK, int step, int activeMonths)
    {
        var k = startK;

        while (true)
        {
            var candidate = OccurrenceAt(anchor, unit, count, k);

            if ((activeMonths & (1 << (candidate.Month - 1))) != 0)
            {
                return candidate;
            }

            k += step;
        }
    }
}

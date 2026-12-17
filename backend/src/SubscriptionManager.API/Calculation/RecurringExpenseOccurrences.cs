// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// Spec 5.1's full occurrence series — the part mini-phase A (ChargeCycleCalculator)
/// deliberately left out, because the card's next/previous ring only needs the
/// ActiveMonths filter. Everything else that needs "the real future charges" (5.4's
/// cancellation deadline, 5.5's upcoming events, 5.6, 5.8's forecast, 5.9's savings bucket)
/// needs every filter the spec describes: a charge is discarded if it falls in a disabled
/// month, before StartDate, after EndDate, or before TrialEndDate (a charge landing exactly
/// on TrialEndDate is still charged).
/// </summary>
public static class RecurringExpenseOccurrences
{
    /// <summary>
    /// Future charge dates for <paramref name="expense"/>, from (and including)
    /// <paramref name="from"/> onward, in ascending order. Empty for a
    /// Paused/Cancelled/incomplete expense (no AnchorDate), or once EndDate is behind us —
    /// both mean there's nothing left to enumerate. Lazy: callers decide how many to
    /// consume (Take/TakeWhile), since without an EndDate the series has no natural end.
    /// </summary>
    public static IEnumerable<DateOnly> FutureOccurrences(RecurringExpense expense, DateOnly from)
    {
        if (expense.Status != ExpenseStatus.Active || expense.IsIncomplete || expense.AnchorDate is null)
        {
            yield break;
        }

        var anchor = expense.AnchorDate.Value;
        var unit = expense.IntervalUnit;
        var count = expense.IntervalCount;

        var k = OccurrenceMath.CeilingK(anchor, unit, count, from);

        while (true)
        {
            var date = OccurrenceMath.OccurrenceAt(anchor, unit, count, k);

            if (expense.EndDate is { } endDate && date > endDate)
            {
                // Occurrences only increase with k, so once we're past EndDate, every
                // later one would be too — nothing more to yield, ever.
                yield break;
            }

            if (IsWithinEveryFilter(expense, date))
            {
                yield return date;
            }

            k++;
        }
    }

    /// <summary>
    /// Spec 5.9 — the last charge on or before <paramref name="today"/>, walking the same
    /// full-filtered series backward instead of forward. Null for a Paused/Cancelled/
    /// incomplete expense, or if the series never reaches back this far (e.g. StartDate is
    /// still in the future) — there's no "previous charge" to report either way.
    /// </summary>
    public static DateOnly? PreviousOccurrence(RecurringExpense expense, DateOnly today)
    {
        if (expense.Status != ExpenseStatus.Active || expense.IsIncomplete || expense.AnchorDate is null)
        {
            return null;
        }

        var anchor = expense.AnchorDate.Value;
        var unit = expense.IntervalUnit;
        var count = expense.IntervalCount;

        // CeilingK(today) is the smallest k with OccurrenceAt(k) >= today — so either that
        // one lands exactly on today (still a valid "previous" charge, <= today), or the
        // true starting point for walking backward is one step earlier.
        var k = OccurrenceMath.CeilingK(anchor, unit, count, today);

        if (OccurrenceMath.OccurrenceAt(anchor, unit, count, k) != today)
        {
            k--;
        }

        while (true)
        {
            var date = OccurrenceMath.OccurrenceAt(anchor, unit, count, k);

            if (expense.StartDate is { } startDate && date < startDate)
            {
                // Occurrences only decrease with k going backward, so once we're before
                // StartDate, every earlier one would be too — nothing to find, ever.
                return null;
            }

            if (IsWithinEveryFilter(expense, date))
            {
                return date;
            }

            k--;
        }
    }

    private static bool IsWithinEveryFilter(RecurringExpense expense, DateOnly date) =>
        (expense.ActiveMonths is not { } activeMonths || (activeMonths & (1 << (date.Month - 1))) != 0)
        && (expense.StartDate is not { } startDate || date >= startDate)
        && (expense.EndDate is not { } endDate || date <= endDate)
        && (expense.TrialEndDate is not { } trialEnd || date >= trialEnd);
}

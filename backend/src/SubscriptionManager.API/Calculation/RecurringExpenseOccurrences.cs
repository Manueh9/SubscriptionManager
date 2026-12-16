// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// Spec 5.1's full occurrence series — the part mini-phase A (ChargeCycleCalculator)
/// deliberately left out, because the card's next/previous ring only needs the
/// ActiveMonths filter. Everything else that needs "the real future charges" (5.4's
/// cancellation deadline, 5.5's upcoming events, and later 5.6/5.8) needs every filter the
/// spec describes: a charge is discarded if it falls in a disabled month, before
/// StartDate, after EndDate, or before TrialEndDate (a charge landing exactly on
/// TrialEndDate is still charged).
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

            var monthActive = expense.ActiveMonths is not { } activeMonths || (activeMonths & (1 << (date.Month - 1))) != 0;
            var afterStart = expense.StartDate is not { } startDate || date >= startDate;
            var afterTrial = expense.TrialEndDate is not { } trialEnd || date >= trialEnd;

            if (monthActive && afterStart && afterTrial)
            {
                yield return date;
            }

            k++;
        }
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// Shared arithmetic for "the k-th occurrence from AnchorDate" (spec 5.1), used by every
/// calculator that needs charge dates: ChargeCycleCalculator (the card's next/previous
/// ring) and RecurringExpenseOccurrences (the full forward series for 5.4/5.5 and beyond).
/// Always computed as AnchorDate + k × interval, for any integer k, never cumulatively from
/// the previous occurrence — so a month-end/Feb 29 clip never carries over.
/// </summary>
internal static class OccurrenceMath
{
    public static DateOnly OccurrenceAt(DateOnly anchor, IntervalUnit unit, int count, int k) => unit switch
    {
        IntervalUnit.Day => anchor.AddDays(k * count),
        IntervalUnit.Week => anchor.AddDays(k * count * 7),
        IntervalUnit.Month => anchor.AddMonths(k * count),
        IntervalUnit.Year => anchor.AddYears(k * count),
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unidad de intervalo no soportada.")
    };

    // Smallest k with OccurrenceAt(k) >= from. The division below is only a fast starting
    // estimate (days/weeks: exact; months/years: approximate, because AddMonths/AddYears
    // clip at month-end or Feb 29 — e.g. Jan 31 -> Feb 28 is "less than a full month" in day
    // terms). The two correction loops below always land on the exact answer regardless,
    // usually after 0-1 steps.
    public static int CeilingK(DateOnly anchor, IntervalUnit unit, int count, DateOnly from)
    {
        var k = unit switch
        {
            IntervalUnit.Day => FloorDiv(from.DayNumber - anchor.DayNumber, count),
            IntervalUnit.Week => FloorDiv(from.DayNumber - anchor.DayNumber, count * 7),
            IntervalUnit.Month => FloorDiv(((from.Year - anchor.Year) * 12) + from.Month - anchor.Month, count),
            IntervalUnit.Year => FloorDiv(from.Year - anchor.Year, count),
            _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unidad de intervalo no soportada.")
        };

        while (OccurrenceAt(anchor, unit, count, k) < from)
        {
            k++;
        }

        while (OccurrenceAt(anchor, unit, count, k - 1) >= from)
        {
            k--;
        }

        return k;
    }

    // Walks outward (step = +1 or -1) from startK until the occurrence's month is one of
    // ActiveMonths' 12 bits (bit 0 = January). Always terminates: RecurringExpense's own
    // validation guarantees at least one bit set.
    public static DateOnly FirstActiveOccurrence(DateOnly anchor, IntervalUnit unit, int count, int startK, int step, int activeMonths)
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

    private static int FloorDiv(int dividend, int divisor) => (int)Math.Floor((double)dividend / divisor);
}

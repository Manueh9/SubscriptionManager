// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Import;

/// <summary>One of spec 9.6's seven named intervals a series' charges can be assigned to.</summary>
public sealed record IntervalAssignment(int Count, IntervalUnit Unit);

/// <summary>Spec 9.6's own three buckets for how a series' amounts behave — not <c>Domain.Enum.AmountMode</c>, which has no "Irregular" (an irregular series never gets Fixed/Variable; see <see cref="RecurrenceConfidence"/>).</summary>
public enum AmountClassification
{
    Fixed,
    Variable,
    Irregular
}

/// <summary>Spec 9.6 step 3's confidence model, content-only — <see cref="SeriesClassifier"/> has no catalog access, so the catalog-match bumps ("tambien coincidencia con catalogo, 2+ cargos y regular" for High; "coincidencia con catalogo con 1 solo cargo" for Medium) are applied on top of this in mini-fase E4.</summary>
public enum RecurrenceConfidence
{
    High,
    Medium,
    NotLikelyFixed
}

/// <summary>
/// The full result of classifying one <see cref="ChargeSeries"/> (spec 9.6 step 3).
/// <see cref="MedianGapDays"/> is the raw median used to assign <see cref="Interval"/> —
/// mini-fase E5 falls back to it (as a plain day count) when no named bucket matched, so a
/// "probablemente no son gastos fijos" entry still gets a descriptive interval to show.
/// </summary>
public sealed record SeriesClassification(IntervalAssignment? Interval, bool IsRegular, AmountClassification Amount, RecurrenceConfidence Confidence, double MedianGapDays);

/// <summary>
/// Spec 9.6, step 3 — mini-fase E3: classifying a series' interval, regularity, amount
/// behaviour and confidence, from its charges alone (content-only; no catalog yet).
/// </summary>
public static class SeriesClassifier
{
    // (low, high, assignment) — spec 9.6's seven buckets, checked in order against the median gap.
    private static readonly (int Low, int High, IntervalAssignment Assignment)[] IntervalBuckets =
    [
        (6, 8, new IntervalAssignment(1, IntervalUnit.Week)),
        (13, 16, new IntervalAssignment(2, IntervalUnit.Week)),
        (27, 33, new IntervalAssignment(1, IntervalUnit.Month)),
        (55, 66, new IntervalAssignment(2, IntervalUnit.Month)),
        (85, 97, new IntervalAssignment(3, IntervalUnit.Month)),
        (170, 195, new IntervalAssignment(6, IntervalUnit.Month)),
        (350, 380, new IntervalAssignment(1, IntervalUnit.Year)),
    ];

    public static SeriesClassification Classify(ChargeSeries series)
    {
        var charges = series.Charges.OrderBy(charge => charge.Date).ToList();
        var gaps = charges.Zip(charges.Skip(1), (first, second) => second.Date.DayNumber - first.Date.DayNumber).ToList();

        var median = Median(gaps.Select(gap => (double)gap).ToList());
        var interval = AssignInterval(median);
        var isRegular = IsRegular(gaps, median, interval);
        var amount = ClassifyAmount(charges.Select(charge => Math.Abs(charge.Amount)).ToList());

        var confidence = DetermineConfidence(charges.Count, isRegular, interval, amount, gaps, median);

        return new SeriesClassification(interval, isRegular, amount, confidence, median);
    }

    private static IntervalAssignment? AssignInterval(double median)
    {
        foreach (var (low, high, assignment) in IntervalBuckets)
        {
            if (median >= low && median <= high)
            {
                return assignment;
            }
        }

        return null;
    }

    /// <summary>"Todos los intervalos estan a +-20% de m. En los mensuales, a +-5 dias." — a flat day tolerance for any monthly-unit bucket (1/2/3/6 months), a percentage everywhere else (weeks, years, or no bucket at all).</summary>
    private static bool IsRegular(IReadOnlyList<int> gaps, double median, IntervalAssignment? interval) =>
        interval is { Unit: IntervalUnit.Month }
            ? gaps.All(gap => Math.Abs(gap - median) <= 5)
            : gaps.All(gap => Math.Abs(gap - median) <= median * 0.20);

    /// <summary>Spec 9.6's Medium fallback: "3 o mas con alguna irregularidad leve (intervalos a +-35%)" — a looser, purely percentage-based check, used only when the strict <see cref="IsRegular"/> test already failed.</summary>
    private static bool HasOnlyMildIrregularity(IReadOnlyList<int> gaps, double median) =>
        gaps.All(gap => Math.Abs(gap - median) <= median * 0.35);

    /// <summary>Spec 9.6's amount rules: fixed if the spread is tiny, variable if it's merely moderate (coefficient of variation), irregular otherwise.</summary>
    private static AmountClassification ClassifyAmount(IReadOnlyList<decimal> amounts)
    {
        var mean = amounts.Average();
        var isFixed = amounts.Max() - amounts.Min() <= Math.Max(0.05m, mean * 0.01m);

        if (isFixed)
        {
            return AmountClassification.Fixed;
        }

        return CoefficientOfVariation(amounts, mean) <= 0.5 ? AmountClassification.Variable : AmountClassification.Irregular;
    }

    private static double CoefficientOfVariation(IReadOnlyList<decimal> amounts, decimal mean)
    {
        if (mean == 0)
        {
            return 0;
        }

        var meanAsDouble = (double)mean;
        var variance = amounts.Average(amount => Math.Pow((double)amount - meanAsDouble, 2));

        return Math.Sqrt(variance) / meanAsDouble;
    }

    /// <summary>
    /// Spec 9.6 step 3's confidence rules, minus the two catalog-match bumps (mini-fase E4):
    /// High needs 3+ regular charges with an assigned interval and a usable amount mode; a
    /// bare 2-charge series can only ever reach Medium (9.6 never grants 2 charges High on
    /// content alone — that only happens through the catalog bump E4 adds); 3+ charges that
    /// fail strict regularity but stay within the looser +-35% band also land on Medium.
    /// </summary>
    private static RecurrenceConfidence DetermineConfidence(
        int chargeCount, bool isRegular, IntervalAssignment? interval, AmountClassification amount, IReadOnlyList<int> gaps, double median)
    {
        if (chargeCount >= 3 && isRegular && interval is not null && amount is AmountClassification.Fixed or AmountClassification.Variable)
        {
            return RecurrenceConfidence.High;
        }

        if (chargeCount == 2 && isRegular && interval is not null)
        {
            return RecurrenceConfidence.Medium;
        }

        if (chargeCount >= 3 && !isRegular && interval is not null && HasOnlyMildIrregularity(gaps, median))
        {
            return RecurrenceConfidence.Medium;
        }

        return RecurrenceConfidence.NotLikelyFixed;
    }

    private static double Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return 0;
        }

        var sorted = values.OrderBy(value => value).ToList();
        var middle = sorted.Count / 2;

        return sorted.Count % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2.0 : sorted[middle];
    }
}

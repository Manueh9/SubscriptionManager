// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="SeriesClassifier"/> (spec 9.6, step 3, content-only — no catalog yet).</summary>
public class SeriesClassificationTests
{
    private static Movement Charge(DateOnly date, decimal amount) => new(date, "CONCEPTO", -amount);

    private static ChargeSeries Series(params (int Year, int Month, int Day, decimal Amount)[] charges) =>
        new(charges.Select(c => Charge(new DateOnly(c.Year, c.Month, c.Day), c.Amount)).ToList());

    [Fact]
    public void Classify_AssignsOneMonth_ToARegularFixedMonthlyService()
    {
        var series = Series((2025, 10, 5, 12.99m), (2025, 11, 5, 12.99m), (2025, 12, 5, 12.99m), (2026, 1, 5, 12.99m));

        var result = SeriesClassifier.Classify(series);

        Assert.Equal(new IntervalAssignment(1, IntervalUnit.Month), result.Interval);
        Assert.True(result.IsRegular);
        Assert.Equal(AmountClassification.Fixed, result.Amount);
        Assert.Equal(RecurrenceConfidence.High, result.Confidence);
    }

    [Theory]
    [InlineData(7, 1, IntervalUnit.Week)]
    [InlineData(14, 2, IntervalUnit.Week)]
    [InlineData(30, 1, IntervalUnit.Month)]
    [InlineData(60, 2, IntervalUnit.Month)]
    [InlineData(90, 3, IntervalUnit.Month)]
    [InlineData(182, 6, IntervalUnit.Month)]
    [InlineData(365, 1, IntervalUnit.Year)]
    public void Classify_AssignsEveryNamedInterval(int gapDays, int expectedCount, IntervalUnit expectedUnit)
    {
        var start = new DateOnly(2025, 1, 1);
        var series = new ChargeSeries([Charge(start, 10m), Charge(start.AddDays(gapDays), 10m), Charge(start.AddDays(gapDays * 2), 10m)]);

        var result = SeriesClassifier.Classify(series);

        Assert.Equal(new IntervalAssignment(expectedCount, expectedUnit), result.Interval);
    }

    [Fact]
    public void Classify_AssignsNoInterval_WhenTheGapFallsBetweenBuckets()
    {
        var start = new DateOnly(2025, 1, 1);
        var series = new ChargeSeries([Charge(start, 10m), Charge(start.AddDays(45), 10m), Charge(start.AddDays(90), 10m)]);

        var result = SeriesClassifier.Classify(series);

        Assert.Null(result.Interval);
        Assert.Equal(RecurrenceConfidence.NotLikelyFixed, result.Confidence);
    }

    [Fact]
    public void Classify_UsesAFlatFiveDayTolerance_ForMonthlyRegularity_NotTwentyPercent()
    {
        // Gaps of 24 and 36 days around a median of exactly 30 (in the "1 month" bucket):
        // a 6-day drift from the median, which 20% of 30 would allow (20% = 6, right at the
        // boundary) but the monthly rule's flat 5-day cap does not.
        var series = Series((2025, 10, 1, 10m), (2025, 10, 25, 10m), (2025, 11, 30, 10m));

        var result = SeriesClassifier.Classify(series);

        Assert.Equal(new IntervalAssignment(1, IntervalUnit.Month), result.Interval);
        Assert.False(result.IsRegular);
    }

    [Fact]
    public void Classify_IsVariable_WhenAmountsSpreadModeratelyButConsistently()
    {
        var series = Series((2025, 10, 12, 4.99m), (2025, 11, 12, 14.98m), (2025, 12, 12, 9.99m), (2026, 1, 12, 12.00m));

        var result = SeriesClassifier.Classify(series);

        Assert.Equal(AmountClassification.Variable, result.Amount);
        Assert.Equal(RecurrenceConfidence.High, result.Confidence);
    }

    [Fact]
    public void Classify_IsIrregularAmount_WhenValuesAreAllOverThePlace()
    {
        var series = Series((2025, 10, 5, 5.00m), (2025, 11, 5, 85.00m), (2025, 12, 5, 12.00m), (2026, 1, 5, 60.00m));

        var result = SeriesClassifier.Classify(series);

        Assert.Equal(AmountClassification.Irregular, result.Amount);
        Assert.Equal(RecurrenceConfidence.NotLikelyFixed, result.Confidence);
    }

    [Fact]
    public void Classify_GivesMediumConfidence_ToTwoRegularChargesWithAnAssignedInterval()
    {
        var series = Series((2025, 12, 5, 12.99m), (2026, 1, 5, 12.99m));

        var result = SeriesClassifier.Classify(series);

        Assert.Equal(RecurrenceConfidence.Medium, result.Confidence);
    }

    [Fact]
    public void Classify_NeverGivesHighConfidence_ToOnlyTwoCharges()
    {
        var series = Series((2025, 12, 5, 12.99m), (2026, 1, 5, 12.99m));

        var result = SeriesClassifier.Classify(series);

        Assert.NotEqual(RecurrenceConfidence.High, result.Confidence);
    }

    [Fact]
    public void Classify_GivesMediumConfidence_ToThreeChargesWithMildIrregularity()
    {
        // Gaps of 26 and 40 days around a median of exactly 33 (still the "1 month" bucket):
        // a 7-day drift fails the monthly rule's flat 5-day cap, but stays within the looser
        // +-35% (35% of 33 is about 11.5 days) that grants Medium instead of the bucket.
        var start = new DateOnly(2025, 10, 1);
        var series = new ChargeSeries([Charge(start, 10m), Charge(start.AddDays(26), 10m), Charge(start.AddDays(66), 10m)]);

        var result = SeriesClassifier.Classify(series);

        Assert.Equal(new IntervalAssignment(1, IntervalUnit.Month), result.Interval);
        Assert.False(result.IsRegular);
        Assert.Equal(RecurrenceConfidence.Medium, result.Confidence);
    }

    [Fact]
    public void Classify_FallsBackToNotLikelyFixed_ForWildlyIrregularCharges()
    {
        var series = Series((2025, 9, 1, 15.00m), (2025, 9, 20, 40.00m), (2025, 11, 2, 8.00m), (2026, 1, 15, 22.00m));

        var result = SeriesClassifier.Classify(series);

        Assert.Equal(RecurrenceConfidence.NotLikelyFixed, result.Confidence);
    }
}

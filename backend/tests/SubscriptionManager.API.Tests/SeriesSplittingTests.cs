// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="SeriesSplitting"/> (spec 9.6, step 2's series-splitting half).</summary>
public class SeriesSplittingTests
{
    private static ConceptGroup Group(params Movement[] charges) => new("CONCEPTO", charges);

    private static Movement Charge(int year, int month, int day, decimal amount) => new(new DateOnly(year, month, day), "CONCEPTO", -amount);

    [Fact]
    public void Split_KeepsASingleMonthlyService_AsOneSeries()
    {
        var group = Group(
            Charge(2025, 11, 5, 12.99m),
            Charge(2025, 12, 5, 12.99m),
            Charge(2026, 1, 5, 12.99m),
            Charge(2026, 2, 5, 12.99m));

        var series = SeriesSplitting.Split(group);

        var single = Assert.Single(series);
        Assert.Equal(4, single.Charges.Count);
    }

    [Fact]
    public void Split_DoesNotSplitAWeeklyService_EvenWithSeveralChargesPerMonth()
    {
        var group = Group(
            Charge(2026, 1, 1, 5.00m), Charge(2026, 1, 8, 5.00m), Charge(2026, 1, 15, 5.00m), Charge(2026, 1, 22, 5.00m),
            Charge(2026, 1, 29, 5.00m), Charge(2026, 2, 5, 5.00m), Charge(2026, 2, 12, 5.00m), Charge(2026, 2, 19, 5.00m));

        var series = SeriesSplitting.Split(group);

        var single = Assert.Single(series);
        Assert.Equal(8, single.Charges.Count);
    }

    [Fact]
    public void Split_SeparatesTwoFixedMonthlyServices_ByDayOfMonthAndAmount()
    {
        // Two mobile lines under the same bank concept, billed on different days for different amounts.
        var group = Group(
            Charge(2025, 11, 5, 20.00m), Charge(2025, 11, 20, 15.00m),
            Charge(2025, 12, 5, 20.00m), Charge(2025, 12, 20, 15.00m),
            Charge(2026, 1, 5, 20.00m), Charge(2026, 1, 20, 15.00m));

        var series = SeriesSplitting.Split(group);

        Assert.Equal(2, series.Count);
        Assert.All(series, s => Assert.Equal(3, s.Charges.Count));
        Assert.Contains(series, s => s.Charges.All(c => c.Amount == -20.00m));
        Assert.Contains(series, s => s.Charges.All(c => c.Amount == -15.00m));
    }

    [Fact]
    public void Split_KeepsAVariableAmountService_TogetherOnTheSameDay()
    {
        // Several Apple purchases grouped into one monthly charge, amount varying each time.
        var group = Group(
            Charge(2025, 11, 12, 4.99m),
            Charge(2025, 12, 12, 14.98m),
            Charge(2026, 1, 12, 9.99m),
            Charge(2026, 2, 13, 29.97m));

        var series = SeriesSplitting.Split(group);

        var single = Assert.Single(series);
        Assert.Equal(4, single.Charges.Count);
    }

    [Fact]
    public void Split_SeparatesByDayOfMonth_EvenWhenAmountsAreBothVariable()
    {
        // Electricity and gas from the same company, same bank concept, different billing days.
        var group = Group(
            Charge(2025, 11, 3, 45.00m), Charge(2025, 11, 18, 30.00m),
            Charge(2025, 12, 4, 52.00m), Charge(2025, 12, 19, 28.00m),
            Charge(2026, 1, 3, 60.00m), Charge(2026, 1, 17, 31.00m));

        var series = SeriesSplitting.Split(group);

        Assert.Equal(2, series.Count);
        Assert.All(series, s => Assert.Equal(3, s.Charges.Count));
    }

    [Fact]
    public void Split_StartsANewSeries_WhenAChargeDoesNotMatchAnyExistingDayGroup()
    {
        var group = Group(
            Charge(2025, 11, 5, 20.00m),
            Charge(2025, 12, 5, 20.00m),
            Charge(2025, 12, 25, 8.00m)); // December has 2 charges — the real collision that triggers splitting

        var series = SeriesSplitting.Split(group);

        Assert.Equal(2, series.Count);
        Assert.Contains(series, s => s.Charges.Count == 2);
        Assert.Contains(series, s => s.Charges.Count == 1);
    }

    [Fact]
    public void Split_ReturnsOneSeries_ForAGroupWithOnlyOneCharge()
    {
        var group = Group(Charge(2026, 1, 5, 12.99m));

        var series = SeriesSplitting.Split(group);

        var single = Assert.Single(series);
        Assert.Single(single.Charges);
    }
}

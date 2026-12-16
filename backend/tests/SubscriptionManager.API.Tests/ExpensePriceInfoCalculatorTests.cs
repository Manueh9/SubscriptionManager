// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="ExpensePriceInfoCalculator"/> (spec 5.6).</summary>
public class ExpensePriceInfoCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    private static RecurringExpense NewExpense(AmountMode amountMode = AmountMode.Fixed, decimal? amount = 100m) =>
        new($"Expense-{Guid.NewGuid()}", ExpenseKind.Insurance, anchorDate: new DateOnly(2026, 1, 1), amountMode: amountMode, amount: amount);

    [Fact]
    public void Calculate_HomeInsuranceExample_FromTheTestDataset()
    {
        // Spec 5.6's own example: charges of 241.80 (2023), 249.00 (2024), 262.40 (2025) and
        // 286.00 (2026) -> priceChange from 262.40 to 286.00 (+8.99%), totalPaid 1039.20.
        var expense = NewExpense();
        var charges = new[]
        {
            new ChargeRecord(expense, new DateOnly(2023, 6, 1), 241.80m, ChargeSource.Manual),
            new ChargeRecord(expense, new DateOnly(2024, 6, 1), 249.00m, ChargeSource.Manual),
            new ChargeRecord(expense, new DateOnly(2025, 6, 1), 262.40m, ChargeSource.Manual),
            new ChargeRecord(expense, new DateOnly(2026, 6, 1), 286.00m, ChargeSource.Manual),
        };

        var info = ExpensePriceInfoCalculator.Calculate(expense, Today, charges, []);

        Assert.NotNull(info.PriceChange);
        Assert.Equal(262.40m, info.PriceChange.From);
        Assert.Equal(286.00m, info.PriceChange.To);
        Assert.Equal(8.99m, info.PriceChange.Percent);
        Assert.Equal(new DateOnly(2025, 6, 1), info.PriceChange.FromDate);
        Assert.Equal(new DateOnly(2026, 6, 1), info.PriceChange.ToDate);
        Assert.Equal(1039.20m, info.TotalPaid);
    }

    [Fact]
    public void Calculate_ReturnsNoPriceChange_WhenTheLastTwoChargesAreEqual()
    {
        var expense = NewExpense();
        var charges = new[]
        {
            new ChargeRecord(expense, new DateOnly(2025, 6, 1), 100m, ChargeSource.Manual),
            new ChargeRecord(expense, new DateOnly(2026, 6, 1), 100m, ChargeSource.Manual),
        };

        var info = ExpensePriceInfoCalculator.Calculate(expense, Today, charges, []);

        Assert.Null(info.PriceChange);
    }

    [Fact]
    public void Calculate_FallsBackToPriceHistory_WhenThereIsNoChargeAtLeastElevenMonthsBeforeTheLastOne()
    {
        var expense = NewExpense();
        var priceHistory = new[] { new PriceHistory(expense, 10m, 12m) };
        var charges = new[] { new ChargeRecord(expense, Today, 12m, ChargeSource.Manual) };

        var info = ExpensePriceInfoCalculator.Calculate(expense, Today, charges, priceHistory);

        Assert.NotNull(info.PriceChange);
        Assert.Equal(10m, info.PriceChange.From);
        Assert.Equal(12m, info.PriceChange.To);
        Assert.Equal(20.00m, info.PriceChange.Percent);
    }

    [Fact]
    public void Calculate_IgnoresPriceHistoryOlderThanTwelveMonths()
    {
        var expense = NewExpense();
        var changedAt = Today.AddMonths(-13).ToDateTime(TimeOnly.MinValue);
        var priceHistory = new[] { new PriceHistory(expense, 10m, 12m, changedAt) };

        var info = ExpensePriceInfoCalculator.Calculate(expense, Today, [], priceHistory);

        Assert.Null(info.PriceChange);
    }

    [Fact]
    public void Calculate_ReturnsNull_WhenThereIsNoChargeAndNoPriceHistory()
    {
        var expense = NewExpense();

        var info = ExpensePriceInfoCalculator.Calculate(expense, Today, [], []);

        Assert.Null(info.PriceChange);
        Assert.Equal(0m, info.TotalPaid);
        Assert.Empty(info.PriceHistorySeries);
    }

    [Fact]
    public void Calculate_NeverComputesAPriceChange_ForNonFixedExpenses()
    {
        var expense = NewExpense(amountMode: AmountMode.Variable, amount: null);
        var charges = new[]
        {
            new ChargeRecord(expense, new DateOnly(2025, 6, 1), 40m, ChargeSource.Manual),
            new ChargeRecord(expense, new DateOnly(2026, 6, 1), 60m, ChargeSource.Manual),
        };

        var info = ExpensePriceInfoCalculator.Calculate(expense, Today, charges, []);

        Assert.Null(info.PriceChange);
        Assert.Equal(100m, info.TotalPaid); // totalPaid/series still apply regardless of mode
        Assert.Equal(2, info.PriceHistorySeries.Count);
    }

    [Fact]
    public void Calculate_BuildsTheSeriesFromCharges_WhenAnyExist()
    {
        var expense = NewExpense();
        var charges = new[]
        {
            new ChargeRecord(expense, new DateOnly(2026, 2, 1), 20m, ChargeSource.Manual),
            new ChargeRecord(expense, new DateOnly(2026, 1, 1), 10m, ChargeSource.Manual),
        };

        var info = ExpensePriceInfoCalculator.Calculate(expense, Today, charges, []);

        Assert.Equal(
            [new PricePoint(new DateOnly(2026, 1, 1), 10m), new PricePoint(new DateOnly(2026, 2, 1), 20m)],
            info.PriceHistorySeries);
    }

    [Fact]
    public void Calculate_BuildsTheSeriesFromPriceHistory_WhenThereAreNoCharges()
    {
        var expense = NewExpense();
        var priceHistory = new[]
        {
            new PriceHistory(expense, 10m, 12m, new DateOnly(2026, 1, 1).ToDateTime(TimeOnly.MinValue)),
            new PriceHistory(expense, 12m, 15m, new DateOnly(2026, 6, 1).ToDateTime(TimeOnly.MinValue)),
        };

        var info = ExpensePriceInfoCalculator.Calculate(expense, Today, [], priceHistory);

        Assert.Equal(
            [new PricePoint(new DateOnly(2026, 1, 1), 12m), new PricePoint(new DateOnly(2026, 6, 1), 15m)],
            info.PriceHistorySeries);
    }
}

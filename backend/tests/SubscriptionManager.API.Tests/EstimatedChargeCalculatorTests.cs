// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="EstimatedChargeCalculator"/> (spec 5.2).</summary>
public class EstimatedChargeCalculatorTests
{
    private static RecurringExpense NewExpense(
        AmountMode amountMode = AmountMode.Fixed,
        decimal? amount = 10m,
        decimal? amountMin = null,
        decimal? amountMax = null,
        DateOnly? promoEndDate = null,
        decimal? priceAfterPromo = null) =>
        new(
            $"Expense-{Guid.NewGuid()}",
            ExpenseKind.Subscription,
            amountMode: amountMode,
            amount: amount,
            amountMin: amountMin,
            amountMax: amountMax,
            promoEndDate: promoEndDate,
            priceAfterPromo: priceAfterPromo);

    private static ChargeRecord NewCharge(RecurringExpense expense, DateOnly date, decimal amount) =>
        new(expense, date, amount, ChargeSource.Manual);

    [Fact]
    public void Calculate_Fixed_ReturnsAmount_AndIsNotAnEstimate()
    {
        var expense = NewExpense(amount: 15.99m);

        var charge = EstimatedChargeCalculator.Calculate(expense, new DateOnly(2026, 1, 1), []);

        Assert.Equal(15.99m, charge.Amount);
        Assert.False(charge.IsEstimate);
    }

    [Fact]
    public void Calculate_Approximate_ReturnsTheMidpoint_AndIsAnEstimate()
    {
        var expense = NewExpense(amountMode: AmountMode.Approximate, amount: null, amountMin: 40m, amountMax: 60m);

        var charge = EstimatedChargeCalculator.Calculate(expense, new DateOnly(2026, 1, 1), []);

        Assert.Equal(50m, charge.Amount);
        Assert.True(charge.IsEstimate);
    }

    [Fact]
    public void Calculate_Variable_WithNoCharges_FallsBackToAmount()
    {
        var expense = NewExpense(amountMode: AmountMode.Variable, amount: 70m);

        var charge = EstimatedChargeCalculator.Calculate(expense, new DateOnly(2026, 1, 1), []);

        Assert.Equal(70m, charge.Amount);
        Assert.True(charge.IsEstimate);
    }

    [Fact]
    public void Calculate_Variable_AveragesTheThreeMostRecentCharges_IgnoringOlderOnes()
    {
        var expense = NewExpense(amountMode: AmountMode.Variable, amount: 999m);
        var charges = new[]
        {
            NewCharge(expense, new DateOnly(2026, 1, 1), 100m), // oldest, ignored
            NewCharge(expense, new DateOnly(2026, 2, 1), 60m),
            NewCharge(expense, new DateOnly(2026, 3, 1), 70m),
            NewCharge(expense, new DateOnly(2026, 4, 1), 80m), // the 3 most recent average to 70
        };

        var charge = EstimatedChargeCalculator.Calculate(expense, new DateOnly(2026, 5, 1), charges);

        Assert.Equal(70m, charge.Amount);
    }

    [Fact]
    public void Calculate_Variable_AveragesFewerThanThree_WhenThatsAllThereIs()
    {
        var expense = NewExpense(amountMode: AmountMode.Variable, amount: 999m);
        var charges = new[]
        {
            NewCharge(expense, new DateOnly(2026, 1, 1), 50m),
            NewCharge(expense, new DateOnly(2026, 2, 1), 70m),
        };

        var charge = EstimatedChargeCalculator.Calculate(expense, new DateOnly(2026, 3, 1), charges);

        Assert.Equal(60m, charge.Amount);
    }

    [Fact]
    public void Calculate_BeforePromoEnds_UsesTheModesNormalAmount()
    {
        var expense = NewExpense(amount: 45m, promoEndDate: new DateOnly(2027, 1, 1), priceAfterPromo: 55m);

        var charge = EstimatedChargeCalculator.Calculate(expense, new DateOnly(2026, 12, 31), []);

        Assert.Equal(45m, charge.Amount);
    }

    [Fact]
    public void Calculate_OnOrAfterPromoEnds_UsesPriceAfterPromo()
    {
        var expense = NewExpense(amount: 45m, promoEndDate: new DateOnly(2027, 1, 1), priceAfterPromo: 55m);

        var onEndDate = EstimatedChargeCalculator.Calculate(expense, new DateOnly(2027, 1, 1), []);
        var afterEndDate = EstimatedChargeCalculator.Calculate(expense, new DateOnly(2027, 6, 1), []);

        Assert.Equal(55m, onEndDate.Amount);
        Assert.Equal(55m, afterEndDate.Amount);
    }

    [Fact]
    public void Calculate_PromoOverride_StillReportsIsEstimate_BasedOnMode()
    {
        // isEstimate depends only on AmountMode (spec 5.2), even when the promo override applies.
        var expense = NewExpense(
            amountMode: AmountMode.Approximate, amount: null, amountMin: 40m, amountMax: 60m,
            promoEndDate: new DateOnly(2027, 1, 1), priceAfterPromo: 55m);

        var charge = EstimatedChargeCalculator.Calculate(expense, new DateOnly(2027, 6, 1), []);

        Assert.Equal(55m, charge.Amount);
        Assert.True(charge.IsEstimate);
    }
}

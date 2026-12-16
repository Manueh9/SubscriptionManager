// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="ExpenseCostCalculator"/> (spec 5.3).</summary>
public class ExpenseCostCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 11, 20);

    private static RecurringExpense NewExpense(
        int intervalCount = 1,
        IntervalUnit intervalUnit = IntervalUnit.Month,
        int? activeMonths = null,
        decimal? amount = 10m,
        DateOnly? trialEndDate = null) =>
        new(
            $"Expense-{Guid.NewGuid()}",
            ExpenseKind.Subscription,
            intervalCount: intervalCount,
            intervalUnit: intervalUnit,
            activeMonths: activeMonths,
            anchorDate: new DateOnly(2026, 1, 1),
            amount: amount,
            trialEndDate: trialEndDate);

    [Fact]
    public void Calculate_ReturnsZero_WhenPaused()
    {
        var expense = NewExpense();
        expense.ChangeStatus(ExpenseStatus.Paused);

        Assert.Equal(ExpenseCost.Zero, ExpenseCostCalculator.Calculate(expense, Today, []));
    }

    [Fact]
    public void Calculate_ReturnsZero_WhenCancelled()
    {
        var expense = NewExpense();
        expense.ChangeStatus(ExpenseStatus.Cancelled);

        Assert.Equal(ExpenseCost.Zero, ExpenseCostCalculator.Calculate(expense, Today, []));
    }

    [Fact]
    public void Calculate_ReturnsZero_WhenIncomplete()
    {
        // No AnchorDate -> incomplete.
        var expense = new RecurringExpense($"Expense-{Guid.NewGuid()}", ExpenseKind.Subscription, amount: 10m);

        Assert.Equal(ExpenseCost.Zero, ExpenseCostCalculator.Calculate(expense, Today, []));
    }

    [Fact]
    public void Calculate_ReturnsZero_WhenStillInFreeTrial()
    {
        var expense = NewExpense(trialEndDate: Today.AddDays(1));

        Assert.Equal(ExpenseCost.Zero, ExpenseCostCalculator.Calculate(expense, Today, []));
    }

    [Fact]
    public void Calculate_CountsTheCharge_WhenTrialEndsToday()
    {
        // Spec 5.3: "TrialEndDate > hoy" is strict, so a trial ending exactly today already counts.
        var expense = NewExpense(amount: 9.99m, trialEndDate: Today);

        var cost = ExpenseCostCalculator.Calculate(expense, Today, []);

        Assert.NotEqual(ExpenseCost.Zero, cost);
    }

    [Fact]
    public void Calculate_Yearly_SimpleCase()
    {
        var expense = NewExpense(intervalUnit: IntervalUnit.Year, amount: 120m);

        var cost = ExpenseCostCalculator.Calculate(expense, Today, []);

        Assert.Equal(1m, cost.ChargesPerYear);
        Assert.Equal(120m, cost.AnnualCost);
        Assert.Equal(10m, cost.MonthlyEquivalent);
    }

    [Fact]
    public void Calculate_ExtracurricularsExample_TenMonthsOfTwelve()
    {
        // Spec 5.3's own example: 60 EUR/month, September through June (10 months) ->
        // 12 x 10/12 = 10 charges/year, 600 EUR/year, 50 EUR/month.
        const int septemberToJune =
            (1 << 0) | (1 << 1) | (1 << 2) | (1 << 3) | (1 << 4) | (1 << 5) | // Jan-Jun
            (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11); // Sep-Dec

        var expense = NewExpense(activeMonths: septemberToJune, amount: 60m);

        var cost = ExpenseCostCalculator.Calculate(expense, Today, []);

        // Rounded for the comparison, not by the calculator itself — spec 5.3 says to compute
        // unrounded and only round when the API returns an amount; chaining 12/1 x 10/12
        // leaves harmless decimal noise many digits past where any real amount would round.
        Assert.Equal(10m, Math.Round(cost.ChargesPerYear, 6));
        Assert.Equal(600m, Math.Round(cost.AnnualCost, 2));
        Assert.Equal(50m, Math.Round(cost.MonthlyEquivalent, 2));
    }

    [Fact]
    public void Calculate_IbiExample_TwoInstallments()
    {
        // Spec 5.3's own example: 198 EUR, monthly unit, active months June + November ->
        // 2 charges/year, 396 EUR/year.
        const int juneAndNovember = (1 << 5) | (1 << 10);

        var expense = NewExpense(activeMonths: juneAndNovember, amount: 198m);

        var cost = ExpenseCostCalculator.Calculate(expense, Today, []);

        Assert.Equal(2m, Math.Round(cost.ChargesPerYear, 6));
        Assert.Equal(396m, Math.Round(cost.AnnualCost, 2));
    }

    [Fact]
    public void Calculate_UsesTheEstimatedChargeAmount_ForVariableExpenses()
    {
        var expense = new RecurringExpense(
            $"Expense-{Guid.NewGuid()}", ExpenseKind.Utility,
            anchorDate: new DateOnly(2026, 1, 1), amountMode: AmountMode.Variable, amount: 999m);
        var charges = new[]
        {
            new ChargeRecord(expense, new DateOnly(2026, 9, 1), 40m, ChargeSource.Manual),
            new ChargeRecord(expense, new DateOnly(2026, 10, 1), 50m, ChargeSource.Manual),
            new ChargeRecord(expense, new DateOnly(2026, 11, 1), 60m, ChargeSource.Manual),
        };

        var cost = ExpenseCostCalculator.Calculate(expense, Today, charges);

        Assert.True(cost.IsEstimate);
        Assert.Equal(50m, cost.CurrentChargeAmount); // average of the 3 charges
        Assert.Equal(600m, cost.AnnualCost); // 50 x 12
    }
}

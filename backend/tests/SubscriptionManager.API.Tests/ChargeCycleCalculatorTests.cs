// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests of <see cref="ChargeCycleCalculator"/> (spec 5.1) — no server, no database.
/// Exhaustively covers the month/year end-of-month clipping edge cases this logic was
/// explicitly designed around (mirroring the ones already fixed once for
/// Subscription.GetNextRenewalDate), plus the ActiveMonths-only filter and the 0.04 floor.
/// </summary>
public class ChargeCycleCalculatorTests
{
    private static RecurringExpense NewExpense(
        DateOnly anchorDate,
        IntervalUnit intervalUnit,
        int intervalCount = 1,
        int? activeMonths = null) =>
        new(
            $"Expense-{Guid.NewGuid()}",
            ExpenseKind.Subscription,
            intervalCount: intervalCount,
            intervalUnit: intervalUnit,
            anchorDate: anchorDate,
            activeMonths: activeMonths,
            amount: 9.99m);

    // --- Status / completeness guards ---

    [Fact]
    public void Calculate_ReturnsNull_WhenPaused()
    {
        var expense = NewExpense(new DateOnly(2026, 1, 1), IntervalUnit.Month);
        expense.ChangeStatus(ExpenseStatus.Paused);

        Assert.Null(ChargeCycleCalculator.Calculate(expense, new DateOnly(2026, 6, 1)));
    }

    [Fact]
    public void Calculate_ReturnsNull_WhenCancelled()
    {
        var expense = NewExpense(new DateOnly(2026, 1, 1), IntervalUnit.Month);
        expense.ChangeStatus(ExpenseStatus.Cancelled);

        Assert.Null(ChargeCycleCalculator.Calculate(expense, new DateOnly(2026, 6, 1)));
    }

    [Fact]
    public void Calculate_ReturnsNull_WhenIncomplete()
    {
        // No AnchorDate -> incomplete.
        var expense = new RecurringExpense($"Expense-{Guid.NewGuid()}", ExpenseKind.Subscription, amount: 9.99m);

        Assert.Null(ChargeCycleCalculator.Calculate(expense, new DateOnly(2026, 6, 1)));
    }

    // --- Monthly, day-31 anchor: the exact example from spec 5.1 ---

    [Theory]
    [InlineData("2027-01-31", "2026-12-31", "2027-01-31")] // today IS the occurrence -> inclusive "next"
    [InlineData("2027-02-01", "2027-01-31", "2027-02-28")]
    [InlineData("2027-03-01", "2027-02-28", "2027-03-31")]
    [InlineData("2027-04-15", "2027-03-31", "2027-04-30")]
    public void Calculate_Monthly_Day31Anchor_NeverDriftsAcrossShortMonths(string todayText, string expectedPreviousText, string expectedNextText)
    {
        var expense = NewExpense(new DateOnly(2027, 1, 31), IntervalUnit.Month);

        var cycle = ChargeCycleCalculator.Calculate(expense, DateOnly.Parse(todayText));

        Assert.Equal(DateOnly.Parse(expectedPreviousText), cycle!.PreviousChargeDate);
        Assert.Equal(DateOnly.Parse(expectedNextText), cycle.NextChargeDate);
    }

    // --- Yearly, Feb 29 anchor: clips on non-leap years, returns to Feb 29 on the next one ---

    [Fact]
    public void Calculate_Yearly_Feb29Anchor_ClipsToFeb28OnNonLeapYears()
    {
        var expense = NewExpense(new DateOnly(2028, 2, 29), IntervalUnit.Year);

        var cycle = ChargeCycleCalculator.Calculate(expense, new DateOnly(2029, 1, 1));

        Assert.Equal(new DateOnly(2028, 2, 29), cycle!.PreviousChargeDate);
        Assert.Equal(new DateOnly(2029, 2, 28), cycle.NextChargeDate);
    }

    [Fact]
    public void Calculate_Yearly_Feb29Anchor_ReturnsToFeb29InTheNextLeapYear()
    {
        var expense = NewExpense(new DateOnly(2028, 2, 29), IntervalUnit.Year);

        var cycle = ChargeCycleCalculator.Calculate(expense, new DateOnly(2032, 1, 1));

        Assert.Equal(new DateOnly(2032, 2, 29), cycle!.NextChargeDate);
    }

    // --- Day / Week units, with a multi-unit interval count ---

    [Fact]
    public void Calculate_EveryThreeDays()
    {
        var expense = NewExpense(new DateOnly(2026, 1, 1), IntervalUnit.Day, intervalCount: 3);

        var cycle = ChargeCycleCalculator.Calculate(expense, new DateOnly(2026, 1, 5));

        Assert.Equal(new DateOnly(2026, 1, 4), cycle!.PreviousChargeDate);
        Assert.Equal(new DateOnly(2026, 1, 7), cycle.NextChargeDate);
    }

    [Fact]
    public void Calculate_EveryTwoWeeks()
    {
        var expense = NewExpense(new DateOnly(2026, 1, 1), IntervalUnit.Week, intervalCount: 2);

        var cycle = ChargeCycleCalculator.Calculate(expense, new DateOnly(2026, 1, 20));

        Assert.Equal(new DateOnly(2026, 1, 15), cycle!.PreviousChargeDate);
        Assert.Equal(new DateOnly(2026, 1, 29), cycle.NextChargeDate);
    }

    // --- ActiveMonths: only this filter applies to the ring pair (spec 5.1) ---

    [Fact]
    public void Calculate_ActiveMonths_SkipsInactiveMonths_IbiExample()
    {
        // June + November, like the spec's own IBI-in-two-installments example.
        const int juneAndNovember = (1 << 5) | (1 << 10);
        var expense = NewExpense(new DateOnly(2026, 6, 15), IntervalUnit.Month, activeMonths: juneAndNovember);

        var cycle = ChargeCycleCalculator.Calculate(expense, new DateOnly(2026, 7, 1));

        Assert.Equal(new DateOnly(2026, 6, 15), cycle!.PreviousChargeDate);
        Assert.Equal(new DateOnly(2026, 11, 15), cycle.NextChargeDate);
    }

    // --- cycleProgress ---

    [Fact]
    public void Calculate_CycleProgress_Is1_WhenTodayIsTheChargeDay()
    {
        var expense = NewExpense(new DateOnly(2026, 1, 1), IntervalUnit.Day);

        var cycle = ChargeCycleCalculator.Calculate(expense, new DateOnly(2026, 1, 1));

        Assert.Equal(0, cycle!.DaysUntilNextCharge);
        Assert.Equal(1, cycle.CycleDays);
        Assert.Equal(1m, cycle.CycleProgress);
    }

    [Fact]
    public void Calculate_CycleProgress_IsFlooredAt0_04_RightAfterACharge()
    {
        // Previous charge Jan 1, next Feb 1 (31-day cycle) — the day right after a charge,
        // raw progress would be 1/31 ≈ 0.032, below the spec's 0.04 floor.
        var expense = NewExpense(new DateOnly(2026, 1, 1), IntervalUnit.Month);

        var cycle = ChargeCycleCalculator.Calculate(expense, new DateOnly(2026, 1, 2));

        Assert.Equal(new DateOnly(2026, 1, 1), cycle!.PreviousChargeDate);
        Assert.Equal(new DateOnly(2026, 2, 1), cycle.NextChargeDate);
        Assert.Equal(0.04m, cycle.CycleProgress);
    }
}

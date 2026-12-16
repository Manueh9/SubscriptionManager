// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="CancellationDeadlineCalculator"/> (spec 5.4).</summary>
public class CancellationDeadlineCalculatorTests
{
    private static RecurringExpense NewExpense(
        DateOnly anchorDate,
        IntervalUnit intervalUnit = IntervalUnit.Month,
        int intervalCount = 1,
        int? noticeAmount = null,
        NoticeUnit? noticeUnit = null) =>
        new(
            $"Expense-{Guid.NewGuid()}",
            ExpenseKind.Insurance,
            intervalCount: intervalCount,
            intervalUnit: intervalUnit,
            anchorDate: anchorDate,
            noticeAmount: noticeAmount,
            noticeUnit: noticeUnit,
            amount: 100m);

    [Fact]
    public void Calculate_ReturnsNull_WhenThereIsNoNoticePeriod()
    {
        var expense = NewExpense(new DateOnly(2026, 1, 1));

        Assert.Null(CancellationDeadlineCalculator.Calculate(expense, new DateOnly(2026, 11, 20)));
    }

    [Fact]
    public void Calculate_ReturnsNull_WhenPaused()
    {
        var expense = NewExpense(new DateOnly(2026, 1, 1), noticeAmount: 1, noticeUnit: NoticeUnit.Month);
        expense.ChangeStatus(ExpenseStatus.Paused);

        Assert.Null(CancellationDeadlineCalculator.Calculate(expense, new DateOnly(2026, 11, 20)));
    }

    [Fact]
    public void Calculate_InsuranceExample_DeadlineIsOneMonthBeforeTheUpcomingRenewal()
    {
        // Spec 5.4's own example: yearly renewal on Jan 15, 1-month notice, today Nov 20
        // 2026 -> the upcoming renewal is Jan 15 2027, deadline Dec 15 2026, 25 days left.
        var expense = NewExpense(
            new DateOnly(2026, 1, 15), intervalUnit: IntervalUnit.Year, noticeAmount: 1, noticeUnit: NoticeUnit.Month);

        var deadline = CancellationDeadlineCalculator.Calculate(expense, new DateOnly(2026, 11, 20));

        Assert.NotNull(deadline);
        Assert.Equal(new DateOnly(2026, 12, 15), deadline.Date);
        Assert.Equal(25, deadline.DaysLeft);
        Assert.Equal(new DateOnly(2027, 1, 15), deadline.RenewalDate);
    }

    [Fact]
    public void Calculate_InsuranceExample_RollsOverToTheNextRenewal_WhenTodaysDeadlineAlreadyPassed()
    {
        // Spec 5.4's own example, continued: today Dec 20 2026 -> Jan 15 2027's deadline
        // (Dec 15 2026) is already behind us, so the answer rolls to the Jan 15 2028
        // renewal, deadline Dec 15 2027.
        var expense = NewExpense(
            new DateOnly(2026, 1, 15), intervalUnit: IntervalUnit.Year, noticeAmount: 1, noticeUnit: NoticeUnit.Month);

        var deadline = CancellationDeadlineCalculator.Calculate(expense, new DateOnly(2026, 12, 20));

        Assert.NotNull(deadline);
        Assert.Equal(new DateOnly(2027, 12, 15), deadline.Date);
        Assert.Equal(new DateOnly(2028, 1, 15), deadline.RenewalDate);
    }

    [Fact]
    public void Calculate_SupportsDayUnitNotice()
    {
        var expense = NewExpense(new DateOnly(2026, 1, 1), noticeAmount: 7, noticeUnit: NoticeUnit.Day);

        var deadline = CancellationDeadlineCalculator.Calculate(expense, new DateOnly(2026, 1, 1));

        Assert.NotNull(deadline);
        Assert.Equal(new DateOnly(2026, 1, 25), deadline.Date); // Feb 1 - 7 days
        Assert.Equal(new DateOnly(2026, 2, 1), deadline.RenewalDate);
    }

    [Fact]
    public void Calculate_SupportsWeekUnitNotice()
    {
        var expense = NewExpense(new DateOnly(2026, 1, 1), noticeAmount: 2, noticeUnit: NoticeUnit.Week);

        var deadline = CancellationDeadlineCalculator.Calculate(expense, new DateOnly(2026, 1, 1));

        Assert.NotNull(deadline);
        Assert.Equal(new DateOnly(2026, 1, 18), deadline.Date); // Feb 1 - 14 days
    }
}

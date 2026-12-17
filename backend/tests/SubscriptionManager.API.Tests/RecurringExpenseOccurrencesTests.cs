// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests of <see cref="RecurringExpenseOccurrences"/> — spec 5.1's full occurrence
/// series (every filter: ActiveMonths, StartDate, EndDate, TrialEndDate), as opposed to
/// ChargeCycleCalculator's ActiveMonths-only ring pair.
/// </summary>
public class RecurringExpenseOccurrencesTests
{
    private static RecurringExpense NewExpense(
        IntervalUnit intervalUnit = IntervalUnit.Month,
        int intervalCount = 1,
        DateOnly? anchorDate = null,
        int? activeMonths = null,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        DateOnly? trialEndDate = null) =>
        new(
            $"Expense-{Guid.NewGuid()}",
            ExpenseKind.Subscription,
            intervalCount: intervalCount,
            intervalUnit: intervalUnit,
            anchorDate: anchorDate ?? new DateOnly(2026, 1, 1),
            activeMonths: activeMonths,
            startDate: startDate,
            endDate: endDate,
            trialEndDate: trialEndDate,
            amount: 10m);

    [Fact]
    public void FutureOccurrences_IsEmpty_WhenPaused()
    {
        var expense = NewExpense();
        expense.ChangeStatus(ExpenseStatus.Paused);

        var occurrences = RecurringExpenseOccurrences.FutureOccurrences(expense, new DateOnly(2026, 11, 20)).Take(3);

        Assert.Empty(occurrences);
    }

    [Fact]
    public void FutureOccurrences_IsEmpty_WhenIncomplete()
    {
        var expense = new RecurringExpense($"Expense-{Guid.NewGuid()}", ExpenseKind.Subscription, amount: 10m);

        var occurrences = RecurringExpenseOccurrences.FutureOccurrences(expense, new DateOnly(2026, 11, 20)).Take(3);

        Assert.Empty(occurrences);
    }

    [Fact]
    public void FutureOccurrences_StartsFromTheGivenDate_Inclusive()
    {
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 15));

        var occurrences = RecurringExpenseOccurrences.FutureOccurrences(expense, new DateOnly(2026, 2, 15)).Take(2).ToList();

        Assert.Equal([new DateOnly(2026, 2, 15), new DateOnly(2026, 3, 15)], occurrences);
    }

    [Fact]
    public void FutureOccurrences_SkipsMonthsNotInActiveMonths()
    {
        // IBI-style: monthly unit, only June and November active.
        const int juneAndNovember = (1 << 5) | (1 << 10);
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 1), activeMonths: juneAndNovember);

        var occurrences = RecurringExpenseOccurrences.FutureOccurrences(expense, new DateOnly(2026, 1, 1)).Take(3).ToList();

        Assert.Equal(
            [new DateOnly(2026, 6, 1), new DateOnly(2026, 11, 1), new DateOnly(2027, 6, 1)],
            occurrences);
    }

    [Fact]
    public void FutureOccurrences_SkipsBeforeStartDate()
    {
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 1), startDate: new DateOnly(2026, 4, 1));

        var first = RecurringExpenseOccurrences.FutureOccurrences(expense, new DateOnly(2026, 1, 1)).First();

        Assert.Equal(new DateOnly(2026, 4, 1), first);
    }

    [Fact]
    public void FutureOccurrences_StopsAfterEndDate()
    {
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 1), endDate: new DateOnly(2026, 3, 1));

        var occurrences = RecurringExpenseOccurrences.FutureOccurrences(expense, new DateOnly(2026, 1, 1)).ToList();

        Assert.Equal([new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1), new DateOnly(2026, 3, 1)], occurrences);
    }

    [Fact]
    public void FutureOccurrences_IncludesTheOccurrenceLandingExactlyOnTrialEndDate()
    {
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 1), trialEndDate: new DateOnly(2026, 3, 1));

        var first = RecurringExpenseOccurrences.FutureOccurrences(expense, new DateOnly(2026, 1, 1)).First();

        Assert.Equal(new DateOnly(2026, 3, 1), first);
    }

    [Fact]
    public void PreviousOccurrence_ReturnsNull_WhenPaused()
    {
        var expense = NewExpense();
        expense.ChangeStatus(ExpenseStatus.Paused);

        Assert.Null(RecurringExpenseOccurrences.PreviousOccurrence(expense, new DateOnly(2026, 11, 20)));
    }

    [Fact]
    public void PreviousOccurrence_ReturnsTheLastOccurrenceOnOrBeforeToday()
    {
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 15));

        var previous = RecurringExpenseOccurrences.PreviousOccurrence(expense, new DateOnly(2026, 3, 1));

        Assert.Equal(new DateOnly(2026, 2, 15), previous);
    }

    [Fact]
    public void PreviousOccurrence_IsInclusive_WhenTodayIsItselfAnOccurrence()
    {
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 15));

        var previous = RecurringExpenseOccurrences.PreviousOccurrence(expense, new DateOnly(2026, 2, 15));

        Assert.Equal(new DateOnly(2026, 2, 15), previous);
    }

    [Fact]
    public void PreviousOccurrence_ReturnsNull_WhenStartDateIsStillInTheFuture()
    {
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 1), startDate: new DateOnly(2026, 6, 1));

        var previous = RecurringExpenseOccurrences.PreviousOccurrence(expense, new DateOnly(2026, 3, 1));

        Assert.Null(previous);
    }

    [Fact]
    public void PreviousOccurrence_RespectsEndDate_EvenWhenWalkingBackward()
    {
        // Anchored monthly from 2026-01-01, but EndDate cuts it off at 2026-03-01 — the raw
        // arithmetic occurrence for 2026-06-01 must not count as "the last charge" on
        // 2026-07-01, since the expense stopped charging well before that.
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 1), endDate: new DateOnly(2026, 3, 1));

        var previous = RecurringExpenseOccurrences.PreviousOccurrence(expense, new DateOnly(2026, 7, 1));

        Assert.Equal(new DateOnly(2026, 3, 1), previous);
    }

    [Fact]
    public void PreviousOccurrence_SkipsMonthsNotInActiveMonths()
    {
        const int juneAndNovember = (1 << 5) | (1 << 10);
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 1), activeMonths: juneAndNovember);

        var previous = RecurringExpenseOccurrences.PreviousOccurrence(expense, new DateOnly(2026, 12, 1));

        Assert.Equal(new DateOnly(2026, 11, 1), previous);
    }
}

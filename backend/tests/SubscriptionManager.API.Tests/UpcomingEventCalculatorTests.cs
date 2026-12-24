// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="UpcomingEventCalculator"/> (spec 5.5).</summary>
public class UpcomingEventCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 11, 20);

    [Fact]
    public void Calculate_ReturnsNoEvents_WhenNothingIsSet()
    {
        var expense = new RecurringExpense(
            $"Expense-{Guid.NewGuid()}", ExpenseKind.Subscription, anchorDate: new DateOnly(2026, 1, 1), amount: 10m);

        Assert.Empty(UpcomingEventCalculator.Calculate(expense, Today, []));
    }

    [Fact]
    public void Calculate_IncludesTheCancellationDeadline_WhenWithinTheHorizon()
    {
        var expense = new RecurringExpense(
            $"Expense-{Guid.NewGuid()}", ExpenseKind.Insurance,
            intervalUnit: IntervalUnit.Year, anchorDate: new DateOnly(2026, 1, 15),
            noticeAmount: 1, noticeUnit: NoticeUnit.Month, amount: 100m);

        var events = UpcomingEventCalculator.Calculate(expense, Today, []);

        var deadlineEvent = Assert.Single(events);
        Assert.Equal(UpcomingEventType.CancellationDeadline, deadlineEvent.Type);
        Assert.Equal(new DateOnly(2026, 12, 15), deadlineEvent.Date);
        Assert.Equal(25, deadlineEvent.DaysLeft);
        Assert.Equal(new DateOnly(2027, 1, 15), deadlineEvent.RenewalDate);
        Assert.Equal(1, deadlineEvent.NoticeAmount);
        Assert.Equal(NoticeUnit.Month, deadlineEvent.NoticeUnit);
        Assert.Equal(expense.Id, deadlineEvent.ExpenseId);
        Assert.Equal(expense.Name, deadlineEvent.ExpenseName);
        Assert.Equal(expense.Kind, deadlineEvent.Kind);
        Assert.Equal(expense.AccentColor, deadlineEvent.AccentColor);
    }

    [Fact]
    public void Calculate_ExcludesTheCancellationDeadline_WhenBeyondTheHorizon()
    {
        var expense = new RecurringExpense(
            $"Expense-{Guid.NewGuid()}", ExpenseKind.Insurance,
            intervalUnit: IntervalUnit.Year, anchorDate: new DateOnly(2026, 1, 15),
            noticeAmount: 1, noticeUnit: NoticeUnit.Month, amount: 100m);

        // 90-day horizon from Jan 1 2026 ends March 31 — Dec 15's deadline is far beyond it.
        var events = UpcomingEventCalculator.Calculate(expense, new DateOnly(2026, 1, 1), []);

        Assert.Empty(events);
    }

    [Fact]
    public void Calculate_IncludesPromoEnd_WithTheCurrentAndPostPromoAmounts()
    {
        var expense = new RecurringExpense(
            $"Expense-{Guid.NewGuid()}", ExpenseKind.Subscription,
            anchorDate: new DateOnly(2026, 1, 1), amount: 5.99m,
            promoEndDate: new DateOnly(2026, 12, 1), priceAfterPromo: 15.99m);

        var events = UpcomingEventCalculator.Calculate(expense, Today, []);

        var promoEvent = Assert.Single(events);
        Assert.Equal(UpcomingEventType.PromoEnd, promoEvent.Type);
        Assert.Equal(new DateOnly(2026, 12, 1), promoEvent.Date);
        Assert.Equal(5.99m, promoEvent.CurrentChargeAmount);
        Assert.Equal(15.99m, promoEvent.PriceAfterPromo);
    }

    [Fact]
    public void Calculate_IncludesTrialEnd_WithTheFirstChargeAmountAfterTheTrial()
    {
        var expense = new RecurringExpense(
            $"Expense-{Guid.NewGuid()}", ExpenseKind.Subscription,
            anchorDate: new DateOnly(2026, 1, 1), amount: 9.99m,
            trialEndDate: new DateOnly(2026, 12, 1));

        var events = UpcomingEventCalculator.Calculate(expense, Today, []);

        var trialEvent = Assert.Single(events);
        Assert.Equal(UpcomingEventType.TrialEnd, trialEvent.Type);
        Assert.Equal(new DateOnly(2026, 12, 1), trialEvent.Date);
        Assert.Equal(9.99m, trialEvent.FirstChargeAfterTrialAmount);
    }

    [Fact]
    public void Calculate_IncludesCommitmentEnd_WithTheEarlyCancellationFee()
    {
        var expense = new RecurringExpense(
            $"Expense-{Guid.NewGuid()}", ExpenseKind.Subscription,
            anchorDate: new DateOnly(2026, 1, 1), amount: 29.99m,
            commitmentEndDate: new DateOnly(2027, 1, 15), earlyCancellationFee: 50m);

        var events = UpcomingEventCalculator.Calculate(expense, new DateOnly(2026, 11, 1), []);

        var commitmentEvent = Assert.Single(events);
        Assert.Equal(UpcomingEventType.CommitmentEnd, commitmentEvent.Type);
        Assert.Equal(new DateOnly(2027, 1, 15), commitmentEvent.Date);
        Assert.Equal(50m, commitmentEvent.EarlyCancellationFee);
    }

    [Fact]
    public void Calculate_IncludesAnEventBeyondTheDefault90DayHorizon_WhenGivenAWiderHorizonExplicitly()
    {
        var expense = new RecurringExpense(
            $"Expense-{Guid.NewGuid()}", ExpenseKind.Insurance,
            intervalUnit: IntervalUnit.Year, anchorDate: new DateOnly(2026, 1, 15),
            noticeAmount: 1, noticeUnit: NoticeUnit.Month, amount: 100m);

        // Same deadline as the test above (far past the default 90-day horizon) — but this
        // time with an explicit, much wider horizon (spec 11.3's calendar passes +12 months).
        var events = UpcomingEventCalculator.Calculate(expense, new DateOnly(2026, 1, 1), [], horizon: new DateOnly(2027, 1, 1));

        var deadlineEvent = Assert.Single(events);
        Assert.Equal(UpcomingEventType.CancellationDeadline, deadlineEvent.Type);
    }

    [Fact]
    public void Calculate_SortsMultipleEventsByDate()
    {
        var expense = new RecurringExpense(
            $"Expense-{Guid.NewGuid()}", ExpenseKind.Subscription,
            anchorDate: new DateOnly(2026, 1, 1), amount: 9.99m,
            trialEndDate: new DateOnly(2026, 12, 10),
            promoEndDate: new DateOnly(2026, 12, 1), priceAfterPromo: 19.99m);

        var events = UpcomingEventCalculator.Calculate(expense, Today, []);

        Assert.Equal(2, events.Count);
        Assert.Equal(UpcomingEventType.PromoEnd, events[0].Type);
        Assert.Equal(UpcomingEventType.TrialEnd, events[1].Type);
    }
}

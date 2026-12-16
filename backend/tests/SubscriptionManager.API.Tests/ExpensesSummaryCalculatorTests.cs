// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests of <see cref="ExpensesSummaryCalculator"/> (spec 5.7). Every expense here
/// is Fixed-amount, so none of these scenarios need real ChargeRecords (Fixed mode ignores
/// them) — convenient, since a RecurringExpense built directly (not through EF Core) always
/// has Id == 0, so multiple test expenses sharing charges keyed by RecurringExpenseId would
/// collide.
/// </summary>
public class ExpensesSummaryCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 6, 15);
    private static readonly ILookup<int, ChargeRecord> NoCharges = Array.Empty<ChargeRecord>().ToLookup(c => c.RecurringExpenseId);

    private static RecurringExpense NewExpense(
        string name,
        ExpenseKind kind = ExpenseKind.Subscription,
        ExpenseStatus status = ExpenseStatus.Active,
        DateOnly? anchorDate = null,
        IntervalUnit intervalUnit = IntervalUnit.Month,
        decimal amount = 10m,
        DateOnly? trialEndDate = null,
        string? accentColor = null)
    {
        var expense = new RecurringExpense(
            name, kind, anchorDate: anchorDate ?? Today, intervalUnit: intervalUnit, amount: amount, trialEndDate: trialEndDate,
            accentColor: accentColor);

        if (status != ExpenseStatus.Active) // a new RecurringExpense is already Active; ChangeStatus rejects a same-status no-op
        {
            expense.ChangeStatus(status);
        }

        return expense;
    }

    [Fact]
    public void Calculate_SumsTotals_OnlyForActiveCompleteNonTrialExpenses()
    {
        var active = NewExpense("Active", amount: 10m); // 12 charges/year x 10 = 120/year, 10/month
        var paused = NewExpense("Paused", status: ExpenseStatus.Paused, amount: 999m);
        var incomplete = new RecurringExpense("Incomplete", ExpenseKind.Subscription, amount: 999m); // no AnchorDate
        var inTrial = NewExpense("InTrial", amount: 999m, trialEndDate: Today.AddDays(5));

        var summary = ExpensesSummaryCalculator.Calculate([active, paused, incomplete, inTrial], Today, NoCharges);

        Assert.Equal(120m, summary.AnnualTotal);
        Assert.Equal(10m, summary.MonthlyTotal);
    }

    [Fact]
    public void Calculate_CategorizesEachExpenseIntoExactlyOneCount()
    {
        var active = NewExpense("Active");
        var paused = NewExpense("Paused", status: ExpenseStatus.Paused);
        var cancelled = NewExpense("Cancelled", status: ExpenseStatus.Cancelled);
        var incomplete = new RecurringExpense("Incomplete", ExpenseKind.Subscription, amount: 10m);
        var inTrial = NewExpense("InTrial", trialEndDate: Today.AddDays(5));

        var summary = ExpensesSummaryCalculator.Calculate([active, paused, cancelled, incomplete, inTrial], Today, NoCharges);

        Assert.Equal(1, summary.ActiveCount);
        Assert.Equal(1, summary.IncompleteCount);
        Assert.Equal(1, summary.TrialCount);
        Assert.Equal(2, summary.InactiveCount); // Paused + Cancelled
    }

    [Fact]
    public void Calculate_CountsTrialEndingTodayAsCounting_NotAsTrial()
    {
        // Spec 5.3's strict ">" comparison, reused here: a trial ending exactly today no
        // longer excludes the expense.
        var expense = NewExpense("Expense", trialEndDate: Today);

        var summary = ExpensesSummaryCalculator.Calculate([expense], Today, NoCharges);

        Assert.Equal(1, summary.ActiveCount);
        Assert.Equal(0, summary.TrialCount);
    }

    [Fact]
    public void Calculate_Next30Days_IncludesChargesWithinTheWindow_Inclusive()
    {
        // A 30-day interval anchored today lands a second occurrence exactly on the window's
        // boundary (today+30) — both should count, per the spec's explicit "inclusive".
        var expense = new RecurringExpense(
            "Expense", ExpenseKind.Subscription, intervalCount: 30, intervalUnit: IntervalUnit.Day, anchorDate: Today, amount: 5m);

        var summary = ExpensesSummaryCalculator.Calculate([expense], Today, NoCharges);

        Assert.Equal(2, summary.Next30Days.Count); // Today, and Today+30
        Assert.Equal(10m, summary.Next30Days.Total);
        Assert.Equal(Today.AddDays(30), summary.Next30Days.Until);
    }

    [Fact]
    public void Calculate_Next30Days_IncludesAChargeRightAfterATrialEnds_EvenWhileStillInTrial()
    {
        // Spec 5.7's own carve-out: the charge the day the trial ends still counts in
        // next30Days, even though the expense itself doesn't count toward annualTotal/
        // activeCount today (it's still "in trial" as of today).
        var expense = NewExpense("Expense", anchorDate: Today, amount: 8m, trialEndDate: Today.AddDays(10));

        var summary = ExpensesSummaryCalculator.Calculate([expense], Today, NoCharges);

        Assert.Equal(0, summary.ActiveCount);
        Assert.Equal(1, summary.TrialCount);
        Assert.True(summary.Next30Days.Count > 0);
        Assert.Contains(summary.Next30Days.Total, new[] { 8m }); // the post-trial charge's amount, at least once
    }

    [Fact]
    public void Calculate_MonthlyToSetAside_OnlyIncludesChargesPerYearOfSixOrFewer()
    {
        var monthly = NewExpense("Monthly", intervalUnit: IntervalUnit.Month, amount: 10m); // 12/year -> excluded
        var yearly = NewExpense("Yearly", intervalUnit: IntervalUnit.Year, amount: 120m); // 1/year -> included

        var summary = ExpensesSummaryCalculator.Calculate([monthly, yearly], Today, NoCharges);

        Assert.Equal(10m, summary.MonthlyToSetAside); // only the yearly one's monthlyEquivalent (120/12)
    }

    [Fact]
    public void Calculate_GroupsByKind_SortedByAnnualDescending()
    {
        var subscriptionSmall = NewExpense("Netflix", kind: ExpenseKind.Subscription, amount: 10m, accentColor: "#111111");
        var subscriptionBig = NewExpense("Spotify", kind: ExpenseKind.Subscription, amount: 15m, accentColor: "#222222");
        var insurance = NewExpense("Seguro", kind: ExpenseKind.Insurance, intervalUnit: IntervalUnit.Year, amount: 500m, accentColor: "#333333");

        var summary = ExpensesSummaryCalculator.Calculate([subscriptionSmall, subscriptionBig, insurance], Today, NoCharges);

        // Insurance: 500/year. Subscription: (10+15) x 12 = 300/year. Insurance comes first.
        Assert.Equal([ExpenseKind.Insurance, ExpenseKind.Subscription], summary.ByKind.Select(k => k.Kind));

        var subscriptionGroup = summary.ByKind.Single(k => k.Kind == ExpenseKind.Subscription);
        Assert.Equal(300m, subscriptionGroup.Annual);
        // Within the group, Spotify (180/year) before Netflix (120/year).
        Assert.Equal(["Spotify", "Netflix"], subscriptionGroup.Expenses.Select(e => e.Name));
    }

    [Fact]
    public void Calculate_CombinesAndSortsUpcomingEvents_AcrossExpenses()
    {
        var later = NewExpense("Zeta", amount: 10m, trialEndDate: Today.AddDays(20));
        var earlier = NewExpense("Alpha", amount: 10m, trialEndDate: Today.AddDays(5));

        var summary = ExpensesSummaryCalculator.Calculate([later, earlier], Today, NoCharges);

        Assert.Equal(2, summary.UpcomingEvents.Count);
        Assert.Equal(["Alpha", "Zeta"], summary.UpcomingEvents.Select(e => e.ExpenseName));
    }
}

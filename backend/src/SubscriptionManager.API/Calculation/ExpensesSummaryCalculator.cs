// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// Spec 5.7 — the dashboard summary across every expense. Unrounded, like the rest of
/// Calculation/ — rounding only happens once, at the API boundary, in the controller.
/// </summary>
public static class ExpensesSummaryCalculator
{
    private const int Next30DaysWindow = 30;
    private const decimal HuchaMaxChargesPerYear = 6m;

    /// <param name="expenses">Every expense — the four counts and next30Days rely on seeing all of them, not just the "active" ones.</param>
    /// <param name="today">"Today", for every calculation inside.</param>
    /// <param name="chargesByExpense">Each expense's own ChargeRecords, keyed by RecurringExpenseId — e.g. from a <c>.ToLookup(charge => charge.RecurringExpenseId)</c>.</param>
    public static ExpensesSummary Calculate(IReadOnlyList<RecurringExpense> expenses, DateOnly today, ILookup<int, ChargeRecord> chargesByExpense)
    {
        var horizon = today.AddDays(Next30DaysWindow);

        decimal annualTotal = 0m, monthlyTotal = 0m, monthlyToSetAside = 0m, next30DaysTotal = 0m;
        var next30DaysCount = 0;
        int activeCount = 0, incompleteCount = 0, trialCount = 0, inactiveCount = 0;

        var byKind = new Dictionary<ExpenseKind, List<KindExpenseSummary>>();
        var kindTotals = new Dictionary<ExpenseKind, (decimal Annual, decimal Monthly)>();
        var events = new List<UpcomingEvent>();

        foreach (var expense in expenses)
        {
            var charges = chargesByExpense[expense.Id].ToList();
            var isActiveAndComplete = expense.Status == ExpenseStatus.Active && !expense.IsIncomplete;

            // Spec 5.7's own carve-out: a charge landing after a trial ends still counts here,
            // even while the expense is still (today) "in trial" — unlike the counts and totals
            // below, which exclude it for as long as that's true.
            if (isActiveAndComplete)
            {
                foreach (var date in RecurringExpenseOccurrences.FutureOccurrences(expense, today).TakeWhile(date => date <= horizon))
                {
                    next30DaysTotal += EstimatedChargeCalculator.Calculate(expense, date, charges).Amount;
                    next30DaysCount++;
                }
            }

            events.AddRange(UpcomingEventCalculator.Calculate(expense, today, charges));

            if (expense.Status != ExpenseStatus.Active)
            {
                inactiveCount++;
                continue;
            }

            if (expense.IsIncomplete)
            {
                incompleteCount++;
                continue;
            }

            if (expense.TrialEndDate is { } trialEnd && trialEnd > today)
            {
                trialCount++;
                continue;
            }

            activeCount++;

            var cost = ExpenseCostCalculator.Calculate(expense, today, charges);
            annualTotal += cost.AnnualCost;
            monthlyTotal += cost.MonthlyEquivalent;

            if (cost.ChargesPerYear is > 0 and <= HuchaMaxChargesPerYear)
            {
                monthlyToSetAside += cost.MonthlyEquivalent;
            }

            if (!byKind.TryGetValue(expense.Kind, out var kindExpenses))
            {
                kindExpenses = [];
                byKind[expense.Kind] = kindExpenses;
                kindTotals[expense.Kind] = (0m, 0m);
            }

            kindExpenses.Add(new KindExpenseSummary(expense.Id, expense.Name, cost.AnnualCost, cost.MonthlyEquivalent, expense.AccentColor));
            var (kindAnnual, kindMonthly) = kindTotals[expense.Kind];
            kindTotals[expense.Kind] = (kindAnnual + cost.AnnualCost, kindMonthly + cost.MonthlyEquivalent);
        }

        var byKindSummaries = byKind
            .Select(entry => new KindSummary(
                entry.Key,
                kindTotals[entry.Key].Annual,
                kindTotals[entry.Key].Monthly,
                entry.Value.OrderByDescending(expense => expense.Annual).ToList()))
            .OrderByDescending(summary => summary.Annual)
            .ToList();

        var upcomingEvents = events.OrderBy(e => e.Date).ThenBy(e => e.ExpenseName).ToList();

        return new ExpensesSummary(
            annualTotal,
            monthlyTotal,
            activeCount,
            incompleteCount,
            trialCount,
            inactiveCount,
            new Next30DaysSummary(next30DaysTotal, next30DaysCount, horizon),
            monthlyToSetAside,
            byKindSummaries,
            upcomingEvents);
    }
}

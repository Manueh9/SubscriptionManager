// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>Spec 5.3 — annual and monthly-equivalent cost.</summary>
public static class ExpenseCostCalculator
{
    /// <param name="expense">The expense.</param>
    /// <param name="today">Today's date — used for the trial check and as the charge date fed to <see cref="EstimatedChargeCalculator"/>.</param>
    /// <param name="charges">The expense's ChargeRecords (any order) — see <see cref="EstimatedChargeCalculator"/>.</param>
    public static ExpenseCost Calculate(RecurringExpense expense, DateOnly today, IReadOnlyList<ChargeRecord> charges)
    {
        if (expense.Status != ExpenseStatus.Active || expense.IsIncomplete || IsInTrial(expense, today))
        {
            return ExpenseCost.Zero;
        }

        var chargesPerYear = RecurringExpense.ChargesPerYear(expense.IntervalCount, expense.IntervalUnit, expense.ActiveMonths);
        var currentCharge = EstimatedChargeCalculator.Calculate(expense, today, charges);
        var annualCost = currentCharge.Amount * chargesPerYear;

        return new ExpenseCost(chargesPerYear, currentCharge.Amount, currentCharge.IsEstimate, annualCost, annualCost / 12m);
    }

    // Spec 5.3: "los que están en prueba gratuita (TrialEndDate > hoy)" — strictly greater, so
    // the charge due the day the trial ends already counts.
    private static bool IsInTrial(RecurringExpense expense, DateOnly today) => expense.TrialEndDate is { } trialEnd && trialEnd > today;
}

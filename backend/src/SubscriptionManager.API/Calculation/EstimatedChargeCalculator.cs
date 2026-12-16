// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>Spec 5.2 — the estimated amount of a charge on a given date.</summary>
public static class EstimatedChargeCalculator
{
    /// <param name="expense">The expense.</param>
    /// <param name="date">The charge's date — only relevant for the PromoEndDate check.</param>
    /// <param name="charges">
    /// Any of the expense's ChargeRecords (any order) — only used for AmountMode.Variable,
    /// which averages the 3 most recent. Pass an empty list for Fixed/Approximate.
    /// </param>
    public static EstimatedCharge Calculate(RecurringExpense expense, DateOnly date, IReadOnlyList<ChargeRecord> charges)
    {
        // Whether a charge is "estimated" depends only on the mode — spec 5.2 says so as a
        // separate, unconditional sentence, independent of the PromoEndDate override below.
        var isEstimate = expense.AmountMode is AmountMode.Variable or AmountMode.Approximate;

        if (expense.PromoEndDate is { } promoEnd && date >= promoEnd && expense.PriceAfterPromo is { } priceAfterPromo)
        {
            return new EstimatedCharge(priceAfterPromo, isEstimate);
        }

        var amount = expense.AmountMode switch
        {
            AmountMode.Fixed => expense.Amount ?? 0m,
            AmountMode.Variable => AverageOfMostRecentCharges(charges) ?? expense.Amount ?? 0m,
            AmountMode.Approximate => ((expense.AmountMin ?? 0m) + (expense.AmountMax ?? 0m)) / 2m,
            _ => throw new ArgumentOutOfRangeException(nameof(expense), expense.AmountMode, "Modo de importe no soportado.")
        };

        return new EstimatedCharge(amount, isEstimate);
    }

    private static decimal? AverageOfMostRecentCharges(IReadOnlyList<ChargeRecord> charges)
    {
        if (charges.Count == 0)
        {
            return null;
        }

        return charges
            .OrderByDescending(charge => charge.Date)
            .ThenByDescending(charge => charge.Id)
            .Take(3)
            .Average(charge => charge.Amount);
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// An expense's cost at its current price (spec 5.3) — ignores future promos and end dates.
/// All zero for an expense that doesn't count towards any total (not active, incomplete, or
/// still in its free trial): spec 5.3 says those "cuentan 0", so this never returns null —
/// callers never need to special-case "no cost" separately from "zero cost".
/// </summary>
public sealed record ExpenseCost(decimal ChargesPerYear, decimal CurrentChargeAmount, bool IsEstimate, decimal AnnualCost, decimal MonthlyEquivalent)
{
    public static readonly ExpenseCost Zero = new(0m, 0m, false, 0m, 0m);
}

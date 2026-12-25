// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Wallos;

/// <summary>Spec 11.2's "Estado" rule (Fase 6, mini-fase C) — each of the three signals is independent; a field simply being absent never triggers Cancelled on its own, only an explicit non-matching value does.</summary>
public static class WallosStatusMapping
{
    public static ExpenseStatus Resolve(string? state, string? active, bool? inactive)
    {
        if (state is not null && !string.Equals(state, "Enabled", StringComparison.OrdinalIgnoreCase))
        {
            return ExpenseStatus.Cancelled;
        }

        if (active is not null && !string.Equals(active, "Yes", StringComparison.OrdinalIgnoreCase))
        {
            return ExpenseStatus.Cancelled;
        }

        if (inactive == true)
        {
            return ExpenseStatus.Cancelled;
        }

        return ExpenseStatus.Active;
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Domain.Entities;

public class PriceHistory
{
    public int Id { get; private set; }

    public int RecurringExpenseId { get; private set; }
    public RecurringExpense RecurringExpense { get; private set; } = null!;

    public decimal OldPrice { get; private set; }
    public decimal NewPrice { get; private set; }
    public DateTime ChangedAt { get; private set; }

    public PriceHistory(RecurringExpense recurringExpense, decimal oldPrice, decimal newPrice)
        : this(recurringExpense, oldPrice, newPrice, DateTime.UtcNow)
    {
    }

    // Internal: only the test project (see InternalsVisibleTo) needs to pin ChangedAt to an
    // exact instant, to test ExpensePriceInfoCalculator's 12-month cutoff (spec 5.6).
    internal PriceHistory(RecurringExpense recurringExpense, decimal oldPrice, decimal newPrice, DateTime changedAt)
    {
        EnsureIsValid(oldPrice, newPrice);

        RecurringExpense = recurringExpense;
        RecurringExpenseId = recurringExpense.Id;
        OldPrice = oldPrice;
        NewPrice = newPrice;
        ChangedAt = changedAt;
    }

    private static void EnsureIsValid(decimal oldPrice, decimal newPrice)
    {
        if (oldPrice < 0)
        {
            throw new ArgumentOutOfRangeException("El precio anterior no puede ser negativo.", innerException: null);
        }

        if (newPrice < 0)
        {
            throw new ArgumentOutOfRangeException("El precio nuevo no puede ser negativo.", innerException: null);
        }

        if (newPrice == oldPrice)
        {
            throw new ArgumentOutOfRangeException("El precio nuevo no puede ser igual al anterior.", innerException: null);
        }
    }

    private PriceHistory()
    {
        // Required by EF Core.
    }
}

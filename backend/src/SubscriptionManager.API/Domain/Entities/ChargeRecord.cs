// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Domain.Entities;

public class ChargeRecord
{
    public int Id { get; private set; }

    public int RecurringExpenseId { get; private set; }
    public RecurringExpense RecurringExpense { get; private set; } = null!;

    public DateOnly Date { get; private set; }
    public decimal Amount { get; private set; }
    public ChargeSource Source { get; private set; }

    public string? BankConcept { get; private set; }
    public string? DedupKey { get; private set; }

    public bool IsDemo { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public ChargeRecord(
        RecurringExpense recurringExpense,
        DateOnly date,
        decimal amount,
        ChargeSource source,
        string? bankConcept = null,
        string? dedupKey = null,
        bool isDemo = false)
    {
        EnsureIsValid(amount, bankConcept, dedupKey);

        RecurringExpense = recurringExpense;
        RecurringExpenseId = recurringExpense.Id;
        Date = date;
        Amount = amount;
        Source = source;
        BankConcept = bankConcept;
        DedupKey = dedupKey;
        IsDemo = isDemo;
        CreatedAt = DateTime.UtcNow;
    }

    private static void EnsureIsValid(decimal amount, string? bankConcept, string? dedupKey)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException("El importe del cobro debe ser mayor que cero.", innerException: null);
        }

        if (bankConcept is { Length: > 200 })
        {
            throw new ArgumentOutOfRangeException("El concepto bancario no puede superar los 200 caracteres.", innerException: null);
        }

        if (dedupKey is { Length: > 64 })
        {
            throw new ArgumentOutOfRangeException("La clave de deduplicación no puede superar los 64 caracteres.", innerException: null);
        }
    }

    private ChargeRecord()
    {
        // Required by EF Core.
    }
}

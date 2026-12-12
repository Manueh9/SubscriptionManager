// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests of <see cref="ChargeRecord"/> — no HTTP server, no database.
/// </summary>
public class ChargeRecordTests
{
    private static RecurringExpense NewRecurringExpense() => new($"Expense-{Guid.NewGuid()}", ExpenseKind.Subscription);

    [Fact]
    public void Constructor_SetsFields_FromTheGivenRecurringExpense()
    {
        var expense = NewRecurringExpense();

        var charge = new ChargeRecord(expense, new DateOnly(2026, 11, 21), 9.99m, ChargeSource.Manual);

        Assert.Equal(expense.Id, charge.RecurringExpenseId);
        Assert.Same(expense, charge.RecurringExpense);
        Assert.Equal(new DateOnly(2026, 11, 21), charge.Date);
        Assert.Equal(9.99m, charge.Amount);
        Assert.Equal(ChargeSource.Manual, charge.Source);
        Assert.False(charge.IsDemo);
    }

    [Fact]
    public void Constructor_SetsBankConceptAndDedupKey_WhenGiven()
    {
        var charge = new ChargeRecord(
            NewRecurringExpense(),
            new DateOnly(2026, 11, 21),
            9.99m,
            ChargeSource.BankImport,
            bankConcept: "NETFLIX.COM",
            dedupKey: "abc123");

        Assert.Equal("NETFLIX.COM", charge.BankConcept);
        Assert.Equal("abc123", charge.DedupKey);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_Throws_WhenAmountIsNotPositive(decimal amount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ChargeRecord(NewRecurringExpense(), new DateOnly(2026, 11, 21), amount, ChargeSource.Manual));

    [Fact]
    public void Constructor_Throws_WhenBankConceptIsTooLong() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ChargeRecord(
                NewRecurringExpense(),
                new DateOnly(2026, 11, 21),
                9.99m,
                ChargeSource.BankImport,
                bankConcept: new string('a', 201)));

    [Fact]
    public void Constructor_Throws_WhenDedupKeyIsTooLong() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ChargeRecord(
                NewRecurringExpense(),
                new DateOnly(2026, 11, 21),
                9.99m,
                ChargeSource.BankImport,
                dedupKey: new string('a', 65)));
}

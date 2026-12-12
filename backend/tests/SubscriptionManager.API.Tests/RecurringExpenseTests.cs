// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests of <see cref="RecurringExpense"/> — no HTTP server, no database.
/// Covers the creation-time defaults (accent color/icon by kind, RemindBeforeCharge),
/// the incomplete-expense bookkeeping, and every validation rule in EnsureIsValid.
/// </summary>
public class RecurringExpenseTests
{
    private static RecurringExpense NewExpense(
        ExpenseKind kind = ExpenseKind.Subscription,
        int intervalCount = 1,
        IntervalUnit intervalUnit = IntervalUnit.Month,
        int? activeMonths = null,
        AmountMode amountMode = AmountMode.Fixed,
        decimal? amount = null,
        decimal? amountMin = null,
        decimal? amountMax = null,
        DateOnly? anchorDate = null,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        decimal? earlyCancellationFee = null,
        decimal? priceAfterPromo = null,
        int? noticeAmount = null,
        NoticeUnit? noticeUnit = null,
        string? accentColor = null,
        string? icon = null,
        string? catalogId = null) =>
        new(
            $"Expense-{Guid.NewGuid()}",
            kind,
            intervalCount: intervalCount,
            intervalUnit: intervalUnit,
            activeMonths: activeMonths,
            anchorDate: anchorDate,
            startDate: startDate,
            endDate: endDate,
            amountMode: amountMode,
            amount: amount,
            amountMin: amountMin,
            amountMax: amountMax,
            earlyCancellationFee: earlyCancellationFee,
            priceAfterPromo: priceAfterPromo,
            noticeAmount: noticeAmount,
            noticeUnit: noticeUnit,
            accentColor: accentColor,
            icon: icon,
            catalogId: catalogId);

    // --- Defaults ---

    [Fact]
    public void Constructor_SetsExpectedDefaults()
    {
        var expense = NewExpense();

        Assert.Equal(ExpenseStatus.Active, expense.Status);
        Assert.Equal(1, expense.IntervalCount);
        Assert.Equal(IntervalUnit.Month, expense.IntervalUnit);
        Assert.Equal(AmountMode.Fixed, expense.AmountMode);
        Assert.True(expense.RemindBeforeDeadline);
        Assert.False(expense.IsDemo);
    }

    [Theory]
    [InlineData(ExpenseKind.Subscription, "#8C9BB4", "play")]
    [InlineData(ExpenseKind.Utility, "#F5B437", "bolt")]
    [InlineData(ExpenseKind.Insurance, "#50BEAA", "shield")]
    [InlineData(ExpenseKind.Tax, "#B4B9C8", "landmark")]
    [InlineData(ExpenseKind.Fee, "#E65A82", "receipt")]
    [InlineData(ExpenseKind.Loan, "#9678DC", "bank")]
    [InlineData(ExpenseKind.Other, "#8F99AA", "receipt")]
    public void Constructor_DefaultsAccentColorAndIcon_ByKind(ExpenseKind kind, string color, string icon)
    {
        var expense = NewExpense(kind: kind);

        Assert.Equal(color, expense.AccentColor);
        Assert.Equal(icon, expense.Icon);
    }

    [Fact]
    public void Constructor_UsesExplicitAccentColorAndIcon_WhenGiven()
    {
        var expense = NewExpense(accentColor: "#123456", icon: "wifi");

        Assert.Equal("#123456", expense.AccentColor);
        Assert.Equal("wifi", expense.Icon);
    }

    [Theory]
    [InlineData(1, IntervalUnit.Month, null, false)] // 12 charges/year
    [InlineData(3, IntervalUnit.Month, null, true)] // 4 charges/year
    [InlineData(1, IntervalUnit.Year, null, true)] // 1 charge/year
    [InlineData(1, IntervalUnit.Week, null, false)] // 52 charges/year
    public void Constructor_DefaultsRemindBeforeCharge_FromChargesPerYear(
        int intervalCount, IntervalUnit intervalUnit, int? activeMonths, bool expectedRemind)
    {
        var expense = NewExpense(intervalCount: intervalCount, intervalUnit: intervalUnit, activeMonths: activeMonths);

        Assert.Equal(expectedRemind, expense.RemindBeforeCharge);
    }

    [Fact]
    public void Constructor_DefaultsRemindBeforeCharge_ReducedByActiveMonths()
    {
        // June + November, like the spec's IBI example: 2 charges/year, well under 6.
        const int juneAndNovember = (1 << 5) | (1 << 10);

        var expense = NewExpense(intervalCount: 1, intervalUnit: IntervalUnit.Month, activeMonths: juneAndNovember);

        Assert.True(expense.RemindBeforeCharge);
    }

    // --- Incomplete bookkeeping ---

    [Fact]
    public void IsIncomplete_IsTrue_WhenAnchorDateIsMissing()
    {
        var expense = NewExpense(amount: 9.99m);

        Assert.True(expense.IsIncomplete);
        Assert.Contains(nameof(RecurringExpense.AnchorDate), expense.MissingFields);
    }

    [Fact]
    public void IsIncomplete_IsTrue_WhenFixedExpenseHasNoAmount()
    {
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 1));

        Assert.True(expense.IsIncomplete);
        Assert.Contains(nameof(RecurringExpense.Amount), expense.MissingFields);
    }

    [Fact]
    public void IsIncomplete_IsTrue_WhenApproximateExpenseHasNoRange()
    {
        var expense = NewExpense(amountMode: AmountMode.Approximate, anchorDate: new DateOnly(2026, 1, 1));

        Assert.True(expense.IsIncomplete);
        Assert.Contains(nameof(RecurringExpense.AmountMin), expense.MissingFields);
        Assert.Contains(nameof(RecurringExpense.AmountMax), expense.MissingFields);
    }

    [Fact]
    public void IsIncomplete_IsFalse_WhenFixedExpenseHasAnchorAndAmount()
    {
        var expense = NewExpense(anchorDate: new DateOnly(2026, 1, 1), amount: 9.99m);

        Assert.False(expense.IsIncomplete);
        Assert.Empty(expense.MissingFields);
    }

    // --- Validation ---

    [Fact]
    public void Constructor_Throws_WhenNameIsEmpty() =>
        Assert.Throws<ArgumentException>(() => new RecurringExpense("   ", ExpenseKind.Other));

    [Fact]
    public void Constructor_Throws_WhenNameIsTooLong() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RecurringExpense(new string('a', 101), ExpenseKind.Other));

    [Fact]
    public void Constructor_Throws_WhenDescriptionIsTooLong() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new RecurringExpense($"Expense-{Guid.NewGuid()}", ExpenseKind.Other, description: new string('a', 501)));

    [Theory]
    [InlineData(0)]
    [InlineData(366)]
    public void Constructor_Throws_WhenIntervalCountIsOutOfRange(int intervalCount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewExpense(intervalCount: intervalCount));

    [Fact]
    public void Constructor_Throws_WhenActiveMonthsIsUsedWithYearlyInterval() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NewExpense(intervalUnit: IntervalUnit.Year, activeMonths: 1));

    [Fact]
    public void Constructor_Throws_WhenActiveMonthsHasNoMonthMarked() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewExpense(activeMonths: 0));

    [Fact]
    public void Constructor_Throws_WhenEndDateIsBeforeStartDate() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NewExpense(startDate: new DateOnly(2026, 6, 1), endDate: new DateOnly(2026, 1, 1)));

    [Fact]
    public void Constructor_Throws_WhenAmountIsNegative() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewExpense(amount: -1m));

    [Fact]
    public void Constructor_Throws_WhenAmountMaxIsLessThanAmountMin() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NewExpense(amountMode: AmountMode.Approximate, amountMin: 10m, amountMax: 5m));

    [Fact]
    public void Constructor_Throws_WhenEarlyCancellationFeeIsNegative() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewExpense(earlyCancellationFee: -1m));

    [Fact]
    public void Constructor_Throws_WhenPriceAfterPromoIsNegative() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewExpense(priceAfterPromo: -1m));

    [Fact]
    public void Constructor_Throws_WhenNoticeAmountHasNoUnit() =>
        Assert.Throws<ArgumentException>(() => NewExpense(noticeAmount: 30));

    [Fact]
    public void Constructor_Throws_WhenNoticeUnitHasNoAmount() =>
        Assert.Throws<ArgumentException>(() => NewExpense(noticeUnit: NoticeUnit.Day));

    [Fact]
    public void Constructor_Throws_WhenNoticeAmountIsOutOfRange() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewExpense(noticeAmount: 0, noticeUnit: NoticeUnit.Day));

    [Fact]
    public void Constructor_Throws_WhenAccentColorHasInvalidFormat() =>
        Assert.Throws<ArgumentException>(() => NewExpense(accentColor: "blue"));

    [Fact]
    public void Constructor_Throws_WhenIconIsNotAValidKey() =>
        Assert.Throws<ArgumentException>(() => NewExpense(icon: "brand-logo"));

    [Fact]
    public void Constructor_Throws_WhenCatalogIdIsTooLong() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewExpense(catalogId: new string('a', 51)));
}

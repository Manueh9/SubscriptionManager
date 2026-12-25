// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Backup;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="BackupBuilder"/> (spec 11.1, Fase 6 mini-fase A).</summary>
public class BackupBuilderTests
{
    private static readonly DateTime ExportedAt = new(2027, 1, 10, 18, 0, 0, DateTimeKind.Utc);

    private static ILookup<int, ChargeRecord> ChargesOf(params ChargeRecord[] charges) => charges.ToLookup(charge => charge.RecurringExpenseId);

    private static ILookup<int, PriceHistory> PriceHistoryOf(params PriceHistory[] history) => history.ToLookup(entry => entry.RecurringExpenseId);

    [Fact]
    public void Build_SetsTheExactFormatAndVersion()
    {
        var document = BackupBuilder.Build(new AppSettings(), [], ChargesOf(), PriceHistoryOf(), [], ExportedAt);

        Assert.Equal("subscription-manager-backup", document.Format);
        Assert.Equal(1, document.Version);
        Assert.Equal(ExportedAt, document.ExportedAt);
    }

    [Fact]
    public void Build_MapsSettings()
    {
        var settings = new AppSettings(paydayDay: 25, paymentsPerYear: 14, extraPayMonths: (1 << 5) | (1 << 11), reminderDaysBefore: 10, reminderHour: 8);

        var document = BackupBuilder.Build(settings, [], ChargesOf(), PriceHistoryOf(), [], ExportedAt);

        Assert.Equal(25, document.Settings.PaydayDay);
        Assert.Equal(14, document.Settings.PaymentsPerYear);
        Assert.Equal(10, document.Settings.ReminderDaysBefore);
        Assert.Equal(8, document.Settings.ReminderHour);
    }

    [Fact]
    public void Build_IncludesTheExpensesOwnFields()
    {
        var expense = new RecurringExpense(
            "Netflix", ExpenseKind.Subscription, anchorDate: new DateOnly(2027, 1, 15), amount: 14.99m, catalogId: "netflix");

        var document = BackupBuilder.Build(new AppSettings(), [expense], ChargesOf(), PriceHistoryOf(), [], ExportedAt);

        var backupExpense = Assert.Single(document.Expenses);
        Assert.Equal("Netflix", backupExpense.Name);
        Assert.Equal(ExpenseKind.Subscription, backupExpense.Kind);
        Assert.Equal(new DateOnly(2027, 1, 15), backupExpense.AnchorDate);
        Assert.Equal(14.99m, backupExpense.Amount);
        Assert.Equal("netflix", backupExpense.CatalogId);
    }

    [Fact]
    public void Build_ExcludesDemoExpenses()
    {
        var realExpense = new RecurringExpense("Netflix", ExpenseKind.Subscription, amount: 14.99m);
        var demoExpense = new RecurringExpense("Demo Expense", ExpenseKind.Subscription, amount: 9.99m, isDemo: true);

        var document = BackupBuilder.Build(new AppSettings(), [realExpense, demoExpense], ChargesOf(), PriceHistoryOf(), [], ExportedAt);

        var backupExpense = Assert.Single(document.Expenses);
        Assert.Equal("Netflix", backupExpense.Name);
    }

    [Fact]
    public void Build_NestsChargesUnderTheirExpense_AndExcludesDemoCharges()
    {
        var expense = new RecurringExpense("Netflix", ExpenseKind.Subscription, amount: 14.99m);
        var realCharge = new ChargeRecord(expense, new DateOnly(2027, 1, 15), 14.99m, ChargeSource.Manual);
        var demoCharge = new ChargeRecord(expense, new DateOnly(2027, 2, 15), 14.99m, ChargeSource.Demo, isDemo: true);

        var document = BackupBuilder.Build(new AppSettings(), [expense], ChargesOf(realCharge, demoCharge), PriceHistoryOf(), [], ExportedAt);

        var backupExpense = Assert.Single(document.Expenses);
        var backupCharge = Assert.Single(backupExpense.Charges);
        Assert.Equal(new DateOnly(2027, 1, 15), backupCharge.Date);
        Assert.Equal(ChargeSource.Manual, backupCharge.Source);
    }

    [Fact]
    public void Build_NestsPriceHistoryUnderTheirExpense()
    {
        var expense = new RecurringExpense("Netflix", ExpenseKind.Subscription, amount: 14.99m);
        var history = new PriceHistory(expense, 12.99m, 14.99m);

        var document = BackupBuilder.Build(new AppSettings(), [expense], ChargesOf(), PriceHistoryOf(history), [], ExportedAt);

        var backupExpense = Assert.Single(document.Expenses);
        var backupHistory = Assert.Single(backupExpense.PriceHistory);
        Assert.Equal(12.99m, backupHistory.OldPrice);
        Assert.Equal(14.99m, backupHistory.NewPrice);
    }

    [Fact]
    public void Build_IncludesImportProfiles()
    {
        var profile = new ImportProfile("a".PadLeft(64, '0'), dateColumn: 0, conceptColumn: 1, amountColumn: 2);

        var document = BackupBuilder.Build(new AppSettings(), [], ChargesOf(), PriceHistoryOf(), [profile], ExportedAt);

        var backupProfile = Assert.Single(document.ImportProfiles);
        Assert.Equal(profile.HeaderSignature, backupProfile.HeaderSignature);
        Assert.Equal(0, backupProfile.DateColumn);
        Assert.Equal(1, backupProfile.ConceptColumn);
        Assert.Equal(2, backupProfile.AmountColumn);
    }
}

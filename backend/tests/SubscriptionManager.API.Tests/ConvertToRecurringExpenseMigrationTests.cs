// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Confirms the hand-written data conversion in the <c>ConvertToRecurringExpense</c> migration
/// (spec 4.8) — not the auto-generated scaffold EF Core would have produced, which dropped and
/// recreated the tables instead of converting them. Seeds the database on the pre-Phase-1
/// schema with real rows (there's no Subscription/Category C# class left to construct them
/// with, so this uses raw SQL matching exactly what the old InitialCreate migration created),
/// then migrates to latest and checks what came out the other side.
/// </summary>
public class ConvertToRecurringExpenseMigrationTests : IDisposable
{
    private readonly string _tempDirectory =
        Path.Combine(Path.GetTempPath(), $"subscription-manager-migration-tests-{Guid.NewGuid():N}");

    public ConvertToRecurringExpenseMigrationTests() => Directory.CreateDirectory(_tempDirectory);

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    private SubscriptionManagerDbContext NewContext(string connectionString) =>
        new(new DbContextOptionsBuilder<SubscriptionManagerDbContext>().UseSqlite(connectionString).Options);

    [Fact]
    public void Migrate_ConvertsExistingSubscriptionsAndCategories_ToRecurringExpenses()
    {
        var connectionString = $"Data Source={Path.Combine(_tempDirectory, "data.db")}";

        using (var context = NewContext(connectionString))
        {
            // Leave the database on the last pre-Phase-1 migration, like a real existing install.
            context.GetService<IMigrator>().Migrate("20261121104413_AddUniqueNameIndexes");

            context.Database.ExecuteSqlRaw(
                """
                INSERT INTO "Categories" ("Id", "Name", "CreatedAt") VALUES
                    (1, 'Streaming', '2026-01-01 00:00:00'),
                    (2, 'Seguros', '2026-01-01 00:00:00');
                """);

            context.Database.ExecuteSqlRaw(
                """
                INSERT INTO "Subscriptions"
                    ("Id", "Name", "Description", "Price", "BillingCycle", "StartDate", "EndDate", "CreatedAt", "UpdatedAt", "Status", "CategoryId")
                VALUES
                    (1, 'Netflix', '', 14.99, 1, '2026-01-15 00:00:00', NULL, '2026-01-15 00:00:00', '2026-01-15 00:00:00', 0, 1),
                    (2, 'Seguro de hogar', 'Poliza anual', 250.00, 2, '2026-03-01 00:00:00', '2027-03-01 00:00:00', '2026-03-01 00:00:00', '2026-03-01 00:00:00', 1, 2);
                """);

            context.Database.ExecuteSqlRaw(
                """
                INSERT INTO "PriceHistories" ("Id", "SubscriptionId", "OldPrice", "NewPrice", "ChangedAt")
                VALUES (1, 1, 12.99, 14.99, '2026-02-01 00:00:00');
                """);
        }

        using (var context = NewContext(connectionString))
        {
            context.Database.Migrate();
        }

        using var finalContext = NewContext(connectionString);

        var tableNames = finalContext.Database
            .SqlQueryRaw<string>("SELECT \"name\" FROM sqlite_master WHERE type = 'table'")
            .ToList();
        Assert.DoesNotContain("Categories", tableNames);
        Assert.DoesNotContain("Subscriptions", tableNames);
        Assert.Contains("RecurringExpenses", tableNames);
        Assert.Contains("ChargeRecords", tableNames);
        Assert.Contains("ImportProfiles", tableNames);
        Assert.Contains("AppSettings", tableNames);

        var netflix = finalContext.RecurringExpenses.Single(expense => expense.Id == 1);
        Assert.Equal("Netflix", netflix.Name);
        Assert.Equal(14.99m, netflix.Amount);
        Assert.Equal(ExpenseKind.Subscription, netflix.Kind);
        Assert.Equal(ExpenseStatus.Active, netflix.Status);
        Assert.Equal(AmountMode.Fixed, netflix.AmountMode);
        Assert.Equal(1, netflix.IntervalCount);
        Assert.Equal(IntervalUnit.Month, netflix.IntervalUnit);
        Assert.Equal(new DateOnly(2026, 1, 15), netflix.AnchorDate);
        Assert.Equal(new DateOnly(2026, 1, 15), netflix.StartDate);
        Assert.Null(netflix.EndDate);
        Assert.Equal("#8C9BB4", netflix.AccentColor);
        Assert.Equal("play", netflix.Icon);
        Assert.False(netflix.RemindBeforeCharge); // 12 charges/year
        Assert.True(netflix.RemindBeforeDeadline);
        Assert.Equal("Categoría anterior: Streaming", netflix.Description);

        var insurance = finalContext.RecurringExpenses.Single(expense => expense.Id == 2);
        Assert.Equal(ExpenseStatus.Paused, insurance.Status);
        Assert.Equal(IntervalUnit.Year, insurance.IntervalUnit);
        Assert.Equal(new DateOnly(2027, 3, 1), insurance.EndDate);
        Assert.True(insurance.RemindBeforeCharge); // 1 charge/year
        Assert.Equal("Poliza anual\nCategoría anterior: Seguros", insurance.Description);

        var settings = finalContext.AppSettings.Single();
        Assert.Equal(1, settings.Id);
        Assert.Null(settings.PaydayDay);
        Assert.Equal(12, settings.PaymentsPerYear);
        Assert.Equal((1 << 5) | (1 << 11), settings.ExtraPayMonths);
        Assert.Equal(7, settings.ReminderDaysBefore);
        Assert.Equal(9, settings.ReminderHour);
        Assert.False(settings.IsDemo);

        var priceHistory = finalContext.PriceHistories.Single();
        Assert.Equal(1, priceHistory.RecurringExpenseId);
        Assert.Equal(12.99m, priceHistory.OldPrice);
        Assert.Equal(14.99m, priceHistory.NewPrice);
    }
}

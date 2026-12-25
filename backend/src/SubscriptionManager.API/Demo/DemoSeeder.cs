// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Demo;

/// <summary>
/// Spec 11.4 (Fase 7, mini-fase A) — persists <see cref="DemoDataset.Build"/>'s 14 expenses.
/// Separate from <see cref="DemoDataset"/> on purpose: that one is pure data, this one is the
/// only piece that actually touches <see cref="SubscriptionManagerDbContext"/> — reused as-is
/// by both this mini-fase's own acceptance test and <c>POST /api/demo</c> (mini-fase B).
/// Leaves transaction management to the caller, same split <c>ImportsController.Commit</c> and
/// <c>BackupController.Restore</c> already use.
/// </summary>
public static class DemoSeeder
{
    public static async Task<IReadOnlyList<RecurringExpense>> SeedAsync(SubscriptionManagerDbContext dbContext, DateOnly today, CatalogDocument catalog)
    {
        var seeds = DemoDataset.Build(today, catalog);
        var expenses = new List<RecurringExpense>();

        foreach (var seed in seeds)
        {
            dbContext.RecurringExpenses.Add(seed.Expense);
            await dbContext.SaveChangesAsync(); // materializes the expense's Id before any ChargeRecord/PriceHistory needs it

            foreach (var charge in seed.Charges)
            {
                dbContext.ChargeRecords.Add(new ChargeRecord(seed.Expense, charge.Date, charge.Amount, ChargeSource.Demo, isDemo: true));
            }

            if (seed.PriceChange is { } priceChange)
            {
                dbContext.PriceHistories.Add(new PriceHistory(seed.Expense, priceChange.OldPrice, priceChange.NewPrice, priceChange.ChangedAt));
            }

            expenses.Add(seed.Expense);
        }

        await dbContext.SaveChangesAsync();

        return expenses;
    }
}

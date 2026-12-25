// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SubscriptionManager.API.Backup;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Controllers;

/// <summary>Spec 11.1, 7.4 — the app's own JSON backup format.</summary>
[ApiController]
[Route("api/backup")]
public class BackupController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider, IOptions<JsonOptions> jsonOptions) : ControllerBase
{
    /// <returns>A downloadable JSON file with every real (non-demo) expense, its charges and price history, settings, and saved import profiles.</returns>
    [HttpGet]
    public async Task<ActionResult> Get()
    {
        var settings = await dbContext.AppSettings.AsNoTracking().FirstOrDefaultAsync() ?? new AppSettings();
        var expenses = await dbContext.RecurringExpenses.AsNoTracking().ToListAsync();
        var expenseIds = expenses.Select(expense => expense.Id).ToList();

        var chargesByExpense = (await dbContext.ChargeRecords.AsNoTracking()
            .Where(charge => expenseIds.Contains(charge.RecurringExpenseId))
            .ToListAsync())
            .ToLookup(charge => charge.RecurringExpenseId);

        var priceHistoryByExpense = (await dbContext.PriceHistories.AsNoTracking()
            .Where(history => expenseIds.Contains(history.RecurringExpenseId))
            .ToListAsync())
            .ToLookup(history => history.RecurringExpenseId);

        var importProfiles = await dbContext.ImportProfiles.AsNoTracking().ToListAsync();

        var exportedAt = timeProvider.GetUtcNow().UtcDateTime;
        var document = BackupBuilder.Build(settings, expenses, chargesByExpense, priceHistoryByExpense, importProfiles, exportedAt);

        // The same JsonSerializerOptions every controller response already goes through
        // (camelCase properties, enums as their member name) — File() bypasses the normal
        // output formatter, so it has to be applied by hand here instead.
        var json = JsonSerializer.SerializeToUtf8Bytes(document, jsonOptions.Value.JsonSerializerOptions);
        var fileName = $"subscription-manager-{exportedAt:yyyy-MM-dd}.json";

        return File(json, "application/json; charset=utf-8", fileName);
    }
}

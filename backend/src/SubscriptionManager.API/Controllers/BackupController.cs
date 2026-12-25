// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SubscriptionManager.API.Backup;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;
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

    /// <summary>
    /// Spec 11.1: validates the upload, backs up the current <c>.db</c> file, then wipes every
    /// table and reloads it from the backup — all inside one transaction, so a failure midway
    /// leaves the database exactly as it was.
    /// </summary>
    /// <param name="file">The <c>.json</c> backup to restore.</param>
    /// <returns>204, or 400 if the file isn't valid JSON or isn't a recognized/supported backup.</returns>
    [HttpPost("restore")]
    public async Task<ActionResult> Restore(IFormFile file)
    {
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);

        BackupDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<BackupDocument>(stream.ToArray(), jsonOptions.Value.JsonSerializerOptions);
        }
        catch (JsonException)
        {
            return BadRequest("El fichero no es un JSON válido.");
        }

        if (document is null || document.Format != BackupBuilder.Format)
        {
            return BadRequest("El fichero no es una copia de seguridad reconocida.");
        }

        if (document.Version != BackupBuilder.Version)
        {
            return BadRequest($"Versión de copia de seguridad no soportada: {document.Version}.");
        }

        // A plain file copy of the .db could miss recent writes still sitting in the WAL —
        // flush them into the main file first, so the safety net this backs up is actually complete.
        await dbContext.Database.ExecuteSqlRawAsync("PRAGMA wal_checkpoint(FULL);");
        DatabaseMigrationService.BackUpNow(dbContext.Database.GetConnectionString()!, timeProvider);

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        await dbContext.ChargeRecords.ExecuteDeleteAsync();
        await dbContext.PriceHistories.ExecuteDeleteAsync();
        await dbContext.RecurringExpenses.ExecuteDeleteAsync();
        await dbContext.ImportProfiles.ExecuteDeleteAsync();
        await dbContext.AppSettings.ExecuteDeleteAsync();

        dbContext.AppSettings.Add(new AppSettings(
            document.Settings.PaydayDay,
            document.Settings.PaymentsPerYear,
            document.Settings.ExtraPayMonths,
            document.Settings.ReminderDaysBefore,
            document.Settings.ReminderHour,
            document.Settings.IsDemo));

        foreach (var backupExpense in document.Expenses)
        {
            var expense = new RecurringExpense(
                backupExpense.Name,
                backupExpense.Kind,
                backupExpense.Description,
                backupExpense.IntervalCount,
                backupExpense.IntervalUnit,
                backupExpense.AnchorDate,
                backupExpense.ActiveMonths,
                backupExpense.StartDate,
                backupExpense.EndDate,
                backupExpense.AmountMode,
                backupExpense.Amount,
                backupExpense.AmountMin,
                backupExpense.AmountMax,
                backupExpense.CommitmentEndDate,
                backupExpense.EarlyCancellationFee,
                backupExpense.PromoEndDate,
                backupExpense.PriceAfterPromo,
                backupExpense.TrialEndDate,
                backupExpense.NoticeAmount,
                backupExpense.NoticeUnit,
                backupExpense.RemindBeforeDeadline,
                backupExpense.AccentColor,
                backupExpense.Icon,
                backupExpense.CatalogId);

            // The constructor always starts an expense off Active (spec default) — restore
            // whatever status the backup actually had.
            if (backupExpense.Status != ExpenseStatus.Active)
            {
                expense.ChangeStatus(backupExpense.Status);
            }

            dbContext.RecurringExpenses.Add(expense);
            await dbContext.SaveChangesAsync(); // materializes expense.Id before any ChargeRecord/PriceHistory needs it

            foreach (var charge in backupExpense.Charges)
            {
                dbContext.ChargeRecords.Add(new ChargeRecord(expense, charge.Date, charge.Amount, charge.Source, charge.BankConcept, charge.DedupKey));
            }

            foreach (var history in backupExpense.PriceHistory)
            {
                // The internal ChangedAt-accepting constructor — PriceHistory.ChangedAt is real
                // data (ExpensePriceInfoCalculator's 12-month cutoff, spec 5.6), not bookkeeping,
                // so restoring it to "now" instead of its original value would be a real bug.
                dbContext.PriceHistories.Add(new PriceHistory(expense, history.OldPrice, history.NewPrice, history.ChangedAt));
            }
        }

        foreach (var profile in document.ImportProfiles)
        {
            dbContext.ImportProfiles.Add(new ImportProfile(
                profile.HeaderSignature,
                profile.DateColumn,
                profile.ConceptColumn,
                profile.AmountColumn,
                profile.DebitColumn,
                profile.CreditColumn,
                profile.SignColumn,
                profile.DateFormat,
                profile.DecimalSeparator));
        }

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }
}

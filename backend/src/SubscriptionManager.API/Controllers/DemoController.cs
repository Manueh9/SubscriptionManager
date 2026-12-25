// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Demo;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Controllers;

/// <summary>Spec 11.4, 7.4 — turning the demo on and off (Fase 7, mini-fase B).</summary>
[ApiController]
[Route("api/demo")]
public class DemoController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider, CatalogService catalogService) : ControllerBase
{
    /// <summary>"POST /api/demo solo funciona si no hay ningun gasto."</summary>
    /// <returns>204, or 409 if at least one expense already exists.</returns>
    [HttpPost]
    public async Task<ActionResult> Post()
    {
        if (await dbContext.RecurringExpenses.AnyAsync())
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, detail: "El modo demo solo se puede activar si no hay ningún gasto.");
        }

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        await DemoSeeder.SeedAsync(dbContext, today, catalogService.Document);

        var settings = await dbContext.AppSettings.FirstOrDefaultAsync();
        if (settings is null)
        {
            settings = new AppSettings();
            dbContext.AppSettings.Add(settings);
        }

        settings.EnableDemo();

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }

    /// <summary>"DELETE /api/demo borra todo lo IsDemo y devuelve los ajustes a sus valores por defecto."</summary>
    /// <returns>204.</returns>
    [HttpDelete]
    public async Task<ActionResult> Delete()
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        // Cascades every demo expense's own ChargeRecords/PriceHistory — the same real,
        // database-level ON DELETE CASCADE the Delete action on RecurringExpensesController
        // already relies on (see Persistence.es.md) — no second pass over ChargeRecords needed.
        await dbContext.RecurringExpenses.Where(expense => expense.IsDemo).ExecuteDeleteAsync();

        var settings = await dbContext.AppSettings.FirstOrDefaultAsync();
        if (settings is not null)
        {
            settings.DisableDemo();
            await dbContext.SaveChangesAsync();
        }

        await transaction.CommitAsync();

        return NoContent();
    }
}

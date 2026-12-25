// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Infrastructure.Persistence;
using SubscriptionManager.API.Wallos;

namespace SubscriptionManager.API.Controllers;

/// <summary>Spec 11.2, 7.4 — importing subscriptions from a Wallos export (Fase 6, mini-fase D, closes the Fase 6 entera). No session like the bank importer's (spec 9.9): nothing is kept between the preview and the commit, so the commit request carries every chosen candidate's full data, already edited if the user changed anything.</summary>
[ApiController]
[Route("api/import/wallos")]
public class WallosImportController(SubscriptionManagerDbContext dbContext, CatalogService catalogService) : ControllerBase
{
    /// <summary>"Analiza un JSON de Wallos y devuelve la lista con avisos, sin guardar."</summary>
    /// <param name="file">The JSON Wallos exported from its own settings.</param>
    /// <returns>200 with every mapped candidate, or 400 if the file isn't valid JSON.</returns>
    [HttpPost("preview")]
    public async Task<ActionResult<WallosPreviewResponse>> Preview(IFormFile file)
    {
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(stream.ToArray());
        }
        catch (JsonException)
        {
            return BadRequest("El fichero no es un JSON válido.");
        }

        using (document)
        {
            var candidates = WallosImportMapping.ParseAndMap(document.RootElement, catalogService.Document);

            return Ok(new WallosPreviewResponse(candidates.Select(ToResponse).ToList()));
        }
    }

    /// <summary>"Crea los gastos elegidos", dentro de una transacción. Spec 11.2 never gives a Wallos subscription any historical charge, so, unlike the bank importer, nothing here ever creates a <see cref="ChargeRecord"/> — there's no merge-with-an-existing-expense step either, since the spec doesn't ask for one.</summary>
    /// <param name="request">The candidates the user chose to import, with any edits already applied.</param>
    /// <returns>200 with the ids of the expenses created.</returns>
    [HttpPost("commit")]
    public async Task<ActionResult<WallosCommitResponse>> Commit(WallosCommitRequest request)
    {
        var newExpenses = new List<RecurringExpense>();

        // Spec 11.4: "mientras dure la demo, todo lo que cree el usuario se marca tambien IsDemo".
        var isDemo = await dbContext.IsDemoActiveAsync();

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        foreach (var candidate in request.Candidates)
        {
            var expense = new RecurringExpense(
                name: candidate.Name,
                kind: candidate.Kind,
                description: candidate.Description,
                intervalCount: candidate.IntervalCount,
                intervalUnit: candidate.IntervalUnit,
                anchorDate: candidate.AnchorDate,
                amountMode: AmountMode.Fixed,
                amount: candidate.Amount,
                accentColor: candidate.AccentColor,
                icon: candidate.Icon,
                catalogId: candidate.CatalogId,
                isDemo: isDemo);

            // The constructor always starts an expense off Active — restore whatever status
            // the Wallos subscription actually had.
            if (candidate.Status != ExpenseStatus.Active)
            {
                expense.ChangeStatus(candidate.Status);
            }

            dbContext.RecurringExpenses.Add(expense);
            newExpenses.Add(expense);
        }

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new WallosCommitResponse(newExpenses.Select(expense => expense.Id).ToList()));
    }

    private static WallosImportCandidateResponse ToResponse(WallosImportCandidate candidate) => new(
        candidate.Name,
        candidate.Kind,
        candidate.AccentColor,
        candidate.Icon,
        candidate.CatalogId,
        candidate.IntervalCount,
        candidate.IntervalUnit,
        candidate.Amount,
        candidate.AnchorDate,
        candidate.Status,
        candidate.Description,
        candidate.Warnings);
}

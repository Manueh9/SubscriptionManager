// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Import;
using SubscriptionManager.API.Imports;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Controllers;

/// <summary>The bank statement importer's sessions and files (spec 9.9, 7.4). The actual detection logic (spec 9.6, 9.7) lives in <c>Import/</c>; this controller only uploads files and reports back what was found.</summary>
[ApiController]
[Route("api/imports")]
public class ImportsController(ImportSessionStore sessions, SubscriptionManagerDbContext dbContext, CatalogService catalogService) : ControllerBase
{
    /// <summary>Spec 7.4: creates a new session with this one file already analyzed.</summary>
    [HttpPost]
    public async Task<ActionResult<ImportSessionResponse>> Create(IFormFile file)
    {
        var session = sessions.Create();
        await AddFile(session, file);

        return Ok(ToResponse(session));
    }

    /// <summary>Spec 7.4: "añade otro fichero a la misma sesion (otro banco u otro periodo)".</summary>
    [HttpPost("{id}/files")]
    public async Task<ActionResult<ImportSessionResponse>> AddFile(string id, IFormFile file)
    {
        var session = sessions.Get(id);
        if (session is null)
        {
            return SessionExpired();
        }

        await AddFile(session, file);

        return Ok(ToResponse(session));
    }

    /// <summary>Spec 7.4: "corrige la asignacion de columnas o la hoja. Vuelve a analizar."</summary>
    [HttpPut("{id}/files/{fileId}/mapping")]
    public async Task<ActionResult<ImportedFileResponse>> UpdateMapping(string id, string fileId, UpdateImportMappingRequest request)
    {
        var session = sessions.Get(id);
        if (session is null)
        {
            return SessionExpired();
        }

        var file = session.Files.FirstOrDefault(f => f.Id == fileId);
        if (file is null)
        {
            return NotFound();
        }

        var savedProfiles = await dbContext.ImportProfiles.ToListAsync();
        var mapping = request.Mapping is { } columns
            ? new ColumnMapping(columns.DateColumn, columns.ConceptColumn, columns.AmountColumn, columns.DebitColumn, columns.CreditColumn, columns.SignColumn, DateFormat: null, DecimalSeparator: null, ImportConfidence.High)
            : null;

        file.Analysis = FileAnalysis.Analyze(file.Content, savedProfiles, sheetName: request.SheetName ?? file.Analysis.SelectedSheetName, mapping: mapping);

        return Ok(ToFileResponse(file));
    }

    /// <summary>Spec 7.4: "cobros detectados, descartados y anuales sugeridos" — spec 9.6/9.7 run over every movement in the session.</summary>
    [HttpGet("{id}/detections")]
    public ActionResult<ImportDetectionsResponse> GetDetections(string id)
    {
        var session = sessions.Get(id);
        if (session is null)
        {
            return SessionExpired();
        }

        var allMovements = session.Files.SelectMany(file => file.Analysis.Movements).ToList();
        var result = SessionDetection.Detect(allMovements, catalogService.Document);

        return Ok(ToDetectionsResponse(result));
    }

    /// <summary>
    /// Spec 9.8, mini-fase H1: creates a new <see cref="RecurringExpense"/> for every accepted
    /// detection, with a <see cref="ChargeRecord"/> per movement. No merge-with-an-existing-
    /// expense yet (H2) and no accepted annual suggestions yet (H3) — every detection becomes
    /// a brand new expense, and the session is deleted once everything is saved.
    /// </summary>
    [HttpPost("{id}/commit")]
    public async Task<ActionResult<CommitImportResponse>> Commit(string id, CommitImportRequest request)
    {
        var session = sessions.Get(id);
        if (session is null)
        {
            return SessionExpired();
        }

        var createdExpenseIds = new List<int>();

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        foreach (var detection in request.Detections)
        {
            var expense = new RecurringExpense(
                name: detection.Name,
                kind: detection.Kind,
                intervalCount: detection.IntervalCount,
                intervalUnit: detection.IntervalUnit,
                anchorDate: detection.AnchorDate,
                activeMonths: detection.ActiveMonths,
                amountMode: detection.AmountMode,
                amount: detection.Amount,
                accentColor: detection.AccentColor,
                icon: detection.Icon,
                catalogId: detection.CatalogId);

            dbContext.RecurringExpenses.Add(expense);
            await dbContext.SaveChangesAsync(); // materializes expense.Id before any ChargeRecord needs it

            foreach (var movement in detection.Movements)
            {
                var amount = Math.Abs(movement.Amount);
                var dedupKey = ChargeDedupKey.Compute(movement.Date, amount, movement.Concept);

                dbContext.ChargeRecords.Add(new ChargeRecord(expense, movement.Date, amount, ChargeSource.BankImport, bankConcept: movement.Concept, dedupKey: dedupKey));
            }

            createdExpenseIds.Add(expense.Id);
        }

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        sessions.Remove(id);

        return Ok(new CommitImportResponse(createdExpenseIds, UpdatedExpenseIds: []));
    }

    /// <summary>Spec 7.4: "cancela y borra la sesion".</summary>
    [HttpDelete("{id}")]
    public ActionResult Delete(string id)
    {
        if (sessions.Get(id) is null)
        {
            return SessionExpired();
        }

        sessions.Remove(id);

        return NoContent();
    }

    private async Task AddFile(ImportSession session, IFormFile file)
    {
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        var content = stream.ToArray();

        var savedProfiles = await dbContext.ImportProfiles.ToListAsync();
        var analysis = FileAnalysis.Analyze(content, savedProfiles);

        session.Files.Add(new ImportedFile { Id = Guid.NewGuid().ToString("n"), FileName = file.FileName, Content = content, Analysis = analysis });
    }

    /// <summary>Spec 9.9: the exact 404 every endpoint that needs an existing session gives once it has expired or never existed.</summary>
    private ObjectResult SessionExpired() =>
        Problem(statusCode: StatusCodes.Status404NotFound, detail: "La importación ha caducado. Vuelve a subir el fichero.");

    private static ImportSessionResponse ToResponse(ImportSession session) =>
        new(session.Id, session.Files.Select(ToFileResponse).ToList());

    private static ImportedFileResponse ToFileResponse(ImportedFile file)
    {
        var analysis = file.Analysis;

        return new ImportedFileResponse(
            file.Id,
            file.FileName,
            analysis.SelectedSheetName,
            analysis.SheetNames,
            analysis.RowCount,
            analysis.DateFrom,
            analysis.DateTo,
            ToMappingResponse(analysis.Mapping),
            analysis.Columns,
            analysis.Mapping.Confidence,
            analysis.Mapping.NeedsConfirmation,
            analysis.UsedSavedProfile,
            analysis.SampleRows.Select(ToMovementResponse).ToList(),
            analysis.SkippedRows);
    }

    private static ImportColumnMappingResponse ToMappingResponse(ColumnMapping mapping) =>
        new(mapping.DateColumn, mapping.ConceptColumn, mapping.AmountColumn, mapping.DebitColumn, mapping.CreditColumn, mapping.SignColumn);

    private static MovementResponse ToMovementResponse(Movement movement) => new(movement.Date, movement.Concept, movement.Amount);

    private static ImportDetectionsResponse ToDetectionsResponse(SessionDetectionResult result) => new(
        result.Detections.Select(ToDetectionResponse).ToList(),
        result.Discarded.Select(ToDetectionResponse).ToList(),
        new AnnualSuggestionsResponse(result.AnnualSuggestions.CoveredMonths, result.AnnualSuggestions.Items));

    private static RecurringChargeDetectionResponse ToDetectionResponse(RecurringChargeDetection detection) => new(
        detection.DetectionId,
        detection.Name,
        detection.Kind,
        detection.AccentColor,
        detection.Icon,
        detection.IntervalCount,
        detection.IntervalUnit,
        detection.AmountMode,
        detection.Amount,
        detection.AnchorDate,
        detection.ActiveMonthsSuggestion,
        detection.Confidence,
        detection.BankConcept,
        detection.Movements.Select(ToMovementResponse).ToList(),
        detection.CatalogId);
}

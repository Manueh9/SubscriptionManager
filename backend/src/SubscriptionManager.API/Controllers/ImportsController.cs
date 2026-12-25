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
    /// Spec 9.8: for every accepted detection, either creates a new <see cref="RecurringExpense"/>
    /// (mini-fase H1) or, if one already exists with the same <c>catalogId</c> or the same
    /// name and kind, only adds whichever movements aren't already on record (mini-fase H2) —
    /// never both. Also creates one incomplete <see cref="RecurringExpense"/> per accepted
    /// annual catalog suggestion, with no amount and no anchor date (mini-fase H3).
    /// </summary>
    [HttpPost("{id}/commit")]
    public async Task<ActionResult<CommitImportResponse>> Commit(string id, CommitImportRequest request)
    {
        var session = sessions.Get(id);
        if (session is null)
        {
            return SessionExpired();
        }

        var createdExpenseIds = new HashSet<int>();
        var updatedExpenseIds = new HashSet<int>();
        var priceChangeCandidates = new List<PriceChangeCandidateResponse>();

        // Spec 11.4: "mientras dure la demo, todo lo que cree el usuario se marca tambien IsDemo".
        var isDemo = await dbContext.IsDemoActiveAsync();

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        foreach (var detection in request.Detections)
        {
            var existingExpense = await FindExistingExpenseAsync(detection);

            if (existingExpense is null)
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
                    catalogId: detection.CatalogId,
                    isDemo: isDemo);

                dbContext.RecurringExpenses.Add(expense);
                await dbContext.SaveChangesAsync(); // materializes expense.Id before any ChargeRecord needs it

                await AddNewChargesAsync(expense, detection.Movements, isDemo);
                createdExpenseIds.Add(expense.Id);
            }
            else
            {
                await AddNewChargesAsync(existingExpense, detection.Movements, isDemo);

                // "Si es Fixed y el ultimo cobro importado tiene un importe distinto de
                // Amount" — detection.Amount already *is* that last charge's amount when the
                // detection itself is Fixed (DetectionAssembly's own "el ultimo importe si es
                // fijo" rule, spec 9.6 step 5), so there's no separate "latest movement" to
                // dig out of detection.Movements here.
                if (existingExpense.AmountMode == AmountMode.Fixed && existingExpense.Amount is { } currentAmount && currentAmount != detection.Amount)
                {
                    priceChangeCandidates.Add(new PriceChangeCandidateResponse(existingExpense.Id, currentAmount, detection.Amount));
                }

                updatedExpenseIds.Add(existingExpense.Id);
            }
        }

        // Spec 9.7: "se proponen sin importe y sin fecha: si el usuario los marca, se crean
        // como gastos incompletos con los valores por defecto del catalogo" — exactly the
        // Create endpoint's catalog-defaults path (RecurringExpensesController.NewExpenseFrom),
        // just with no request to layer on top. No merge-with-existing check here, unlike the
        // detections above: a manual "add from catalog" never dedupes by catalogId either (no
        // unique constraint on it), so accepting the same annual suggestion twice behaves the
        // same way adding it by hand twice would.
        var newAnnualExpenses = new List<RecurringExpense>();
        foreach (var catalogId in request.AcceptedAnnualCatalogIds ?? [])
        {
            if (catalogService.FindById(catalogId) is not { } catalogItem)
            {
                continue;
            }

            var expense = NewExpenseFromCatalog(catalogItem, isDemo);
            dbContext.RecurringExpenses.Add(expense);
            newAnnualExpenses.Add(expense);
        }

        await dbContext.SaveChangesAsync(); // materializes every new annual expense's Id
        await transaction.CommitAsync();

        foreach (var expense in newAnnualExpenses)
        {
            createdExpenseIds.Add(expense.Id);
        }

        sessions.Remove(id);

        return Ok(new CommitImportResponse(createdExpenseIds.ToList(), updatedExpenseIds.ToList(), priceChangeCandidates));
    }

    /// <summary>Spec 9.8: "si ya existe un gasto con el mismo catalogId, o con el mismo nombre y tipo, no crea otro." <c>catalogId</c> wins when it's present and matches something — a coincidental name+kind match is weaker evidence than an explicit catalog identity.</summary>
    private async Task<RecurringExpense?> FindExistingExpenseAsync(CommitDetectionRequest detection)
    {
        if (detection.CatalogId is not null)
        {
            var byCatalogId = await dbContext.RecurringExpenses.FirstOrDefaultAsync(expense => expense.CatalogId == detection.CatalogId);
            if (byCatalogId is not null)
            {
                return byCatalogId;
            }
        }

        return await dbContext.RecurringExpenses.FirstOrDefaultAsync(expense => expense.Name == detection.Name && expense.Kind == detection.Kind);
    }

    /// <summary>Spec 9.7's "gasto incompleto con los valores por defecto del catalogo" — no <c>Amount</c>, no <c>AnchorDate</c>, exactly what <see cref="RecurringExpense.IsIncomplete"/> checks for.</summary>
    private static RecurringExpense NewExpenseFromCatalog(CatalogItem catalogItem, bool isDemo) => new(
        name: catalogItem.Name,
        kind: catalogItem.Kind,
        intervalCount: catalogItem.IntervalCount,
        intervalUnit: catalogItem.IntervalUnit,
        activeMonths: catalogItem.ActiveMonths,
        amountMode: catalogItem.AmountMode,
        accentColor: catalogItem.AccentColor,
        icon: catalogItem.Icon,
        catalogId: catalogItem.Id,
        noticeAmount: catalogItem.Notice?.Amount,
        noticeUnit: catalogItem.Notice?.Unit,
        isDemo: isDemo);

    /// <summary>Adds one <see cref="ChargeRecord"/> per movement that isn't already on record for this expense — "los duplicados se saltan por DedupKey" (spec 9.8).</summary>
    private async Task AddNewChargesAsync(RecurringExpense expense, IReadOnlyList<MovementResponse> movements, bool isDemo)
    {
        foreach (var movement in movements)
        {
            var amount = Math.Abs(movement.Amount);
            var dedupKey = ChargeDedupKey.Compute(movement.Date, amount, movement.Concept);

            var alreadyExists = await dbContext.ChargeRecords.AnyAsync(charge => charge.RecurringExpenseId == expense.Id && charge.DedupKey == dedupKey);
            if (alreadyExists)
            {
                continue;
            }

            dbContext.ChargeRecords.Add(new ChargeRecord(expense, movement.Date, amount, ChargeSource.BankImport, bankConcept: movement.Concept, dedupKey: dedupKey, isDemo: isDemo));
        }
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

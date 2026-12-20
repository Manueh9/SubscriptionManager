// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;

namespace SubscriptionManager.API.Import;

/// <summary>Everything spec 7.4's <c>POST /api/imports</c> response needs for one file, already computed.</summary>
public sealed record FileAnalysisResult(
    IReadOnlyList<string> SheetNames,
    string SelectedSheetName,
    int RowCount,
    IReadOnlyList<string> Columns,
    ColumnMapping Mapping,
    bool UsedSavedProfile,
    DateOnly? DateFrom,
    DateOnly? DateTo,
    IReadOnlyList<Movement> SampleRows,
    int SkippedRows,
    IReadOnlyList<Movement> Movements);

/// <summary>
/// Mini-fase G1's composition root: reading a file (9.2), finding its header and columns
/// (9.3, 9.4 — now with real saved <see cref="ImportProfile"/>s), and normalizing to
/// movements (9.5), as one pure function over a file's raw bytes. The session/HTTP layer
/// (<c>Imports/</c>) calls this; it never touches a database or the filesystem itself.
/// </summary>
public static class FileAnalysis
{
    private const int SampleRowCount = 5;

    /// <param name="content">The raw file bytes — never written to disk anywhere in this pipeline (spec 9.2's privacy rule).</param>
    /// <param name="savedProfiles">Every <see cref="ImportProfile"/> already on record, so a matching header signature can be applied directly (spec 9.4's "perfiles recordados").</param>
    /// <param name="sheetName">Overrides automatic sheet selection — spec 7.4's "corrige... la hoja".</param>
    /// <param name="mapping">
    /// Overrides both the saved-profile lookup and content-based detection — spec 7.4's
    /// "corrige la asignación de columnas". A caller building this by hand from just the
    /// column indices (spec 7.4's <c>PUT .../mapping</c>) can leave <see cref="ColumnMapping.DecimalSeparator"/>
    /// null — it's filled in from the resolved amount/debit/credit column's own content,
    /// same as automatic detection would, instead of silently defaulting to a comma.
    /// </param>
    public static FileAnalysisResult Analyze(byte[] content, IReadOnlyList<ImportProfile> savedProfiles, string? sheetName = null, ColumnMapping? mapping = null)
    {
        var spreadsheet = SpreadsheetReader.Read(content);
        var sheet = sheetName is null ? SelectSheet(spreadsheet) : FindSheet(spreadsheet, sheetName);

        var headerResult = HeaderDetection.Detect(sheet.Rows);
        var headerRow = headerResult.HeaderRowIndex is { } headerIndex ? sheet.Rows[headerIndex] : null;
        var dataRows = sheet.Rows.Skip(headerResult.DataStartRow).ToList();

        var (resolvedMapping, usedSavedProfile) = ResolveMapping(mapping, headerRow, dataRows, savedProfiles);
        var normalization = MovementNormalization.Normalize(dataRows, resolvedMapping);

        return new FileAnalysisResult(
            spreadsheet.Sheets.Select(s => s.Name).ToList(),
            sheet.Name,
            dataRows.Count,
            headerRow?.Select(cell => cell.Text).ToList() ?? [],
            resolvedMapping,
            usedSavedProfile,
            normalization.Movements.Count > 0 ? normalization.Movements.Min(movement => movement.Date) : null,
            normalization.Movements.Count > 0 ? normalization.Movements.Max(movement => movement.Date) : null,
            normalization.Movements.Take(SampleRowCount).ToList(),
            normalization.SkippedRows,
            normalization.Movements);
    }

    private static (ColumnMapping Mapping, bool UsedSavedProfile) ResolveMapping(
        ColumnMapping? mappingOverride, IReadOnlyList<Cell>? headerRow, IReadOnlyList<IReadOnlyList<Cell>> dataRows, IReadOnlyList<ImportProfile> savedProfiles)
    {
        if (mappingOverride is not null)
        {
            var decimalSeparator = mappingOverride.DecimalSeparator ?? DetermineDecimalSeparator(dataRows, mappingOverride);
            return (mappingOverride with { DecimalSeparator = decimalSeparator }, false);
        }

        if (headerRow is not null && SavedImportProfiles.TryFind(HeaderSignature.Compute(headerRow), savedProfiles) is { } savedProfile)
        {
            return (SavedImportProfiles.ToColumnMapping(savedProfile), true);
        }

        return (ColumnDetection.Detect(dataRows, headerRow), false);
    }

    /// <summary>Same idea as <see cref="ColumnDetection"/>'s own detection: read the decimal separator from whichever column(s) actually hold the amount, not a fixed default.</summary>
    private static char? DetermineDecimalSeparator(IReadOnlyList<IReadOnlyList<Cell>> dataRows, ColumnMapping mapping)
    {
        var amountColumns = new[] { mapping.AmountColumn, mapping.DebitColumn, mapping.CreditColumn }.Where(column => column is not null).Select(column => column!.Value).ToList();

        if (amountColumns.Count == 0)
        {
            return null;
        }

        var texts = amountColumns
            .SelectMany(column => dataRows.Select(row => column < row.Count ? row[column] : Cell.Empty))
            .Where(cell => cell.Number is null && cell.Date is null)
            .Select(cell => cell.Text);

        return AmountParsing.DetermineDecimalSeparator(texts);
    }

    /// <summary>Spec 9.2: "si hay varias hojas, elige la que tenga mas filas con cabecera detectable" — among the sheets where a header was actually found, the one with the most rows; with none, simply the biggest sheet, worked headerless.</summary>
    private static SpreadsheetSheet SelectSheet(Spreadsheet spreadsheet)
    {
        var candidates = spreadsheet.Sheets.Select(sheet => (Sheet: sheet, Header: HeaderDetection.Detect(sheet.Rows))).ToList();
        var withHeader = candidates.Where(candidate => candidate.Header.HeaderRowIndex is not null).ToList();
        var pool = withHeader.Count > 0 ? withHeader : candidates;

        return pool.OrderByDescending(candidate => candidate.Sheet.Rows.Count).First().Sheet;
    }

    private static SpreadsheetSheet FindSheet(Spreadsheet spreadsheet, string sheetName) =>
        spreadsheet.Sheets.FirstOrDefault(sheet => sheet.Name == sheetName)
        ?? throw new ArgumentException($"La hoja \"{sheetName}\" no existe en este fichero.");
}

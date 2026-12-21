// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.3's result: either a header row was found, or the sheet is worked "sin cabecera"
/// starting from row 0.
/// </summary>
public sealed record HeaderDetectionResult(int? HeaderRowIndex, int DataStartRow);

/// <summary>
/// Spec 9.3 — "encontrar la cabecera": scores the first 30 rows as candidate headers and
/// picks the best one, or reports "no header" so the caller falls back to content-only
/// detection from row 0.
/// </summary>
public static class HeaderDetection
{
    private const int MaxRowsScanned = 30;
    private const int StabilityWindow = 10;
    private const double StabilityThreshold = 0.9;

    public static HeaderDetectionResult Detect(IReadOnlyList<IReadOnlyList<Cell>> rows)
    {
        var limit = Math.Min(MaxRowsScanned, rows.Count);
        var bestRow = -1;
        var bestScore = 0;

        for (var i = 0; i < limit; i++)
        {
            var score = ScoreRow(rows, i);

            if (score > bestScore)
            {
                bestScore = score;
                bestRow = i;
            }
        }

        return bestRow >= 0 ? new HeaderDetectionResult(bestRow, bestRow + 1) : new HeaderDetectionResult(null, 0);
    }

    /// <summary>
    /// Spec 9.3's three signals, combined into one score: text-majority (10), a synonym hit
    /// per matching cell (5 each) and stable date/number columns below (10). A row needs at
    /// least one signal to ever be picked — an all-empty or all-noise row scores 0 and loses
    /// to "no header" (<see cref="Detect"/> only accepts a strictly positive score).
    /// </summary>
    private static int ScoreRow(IReadOnlyList<IReadOnlyList<Cell>> rows, int rowIndex)
    {
        var row = rows[rowIndex];
        var nonEmptyCells = row.Where(cell => !cell.IsEmpty).ToList();

        if (nonEmptyCells.Count == 0)
        {
            return 0;
        }

        // Text-majority gates the row, rather than just adding to its score: a data row's
        // columns are trivially "stable" below it too (the whole table is), so without this
        // gate a data row would score purely on stability and could outscore the real header.
        var textCellCount = nonEmptyCells.Count(ContentHeuristics.LooksLikeText);
        if (textCellCount * 2 <= nonEmptyCells.Count)
        {
            return 0;
        }

        var score = 10;
        score += nonEmptyCells.Count(cell => ColumnSynonyms.IsKnownSynonym(cell.Text)) * 5;

        if (HasStableColumnsBelow(rows, rowIndex))
        {
            score += 10;
        }

        return score;
    }

    /// <summary>"Las filas de debajo tienen fechas y numeros en columnas estables" — at least one column below is mostly dates, and at least one is mostly numbers, each over its own non-empty cells.</summary>
    private static bool HasStableColumnsBelow(IReadOnlyList<IReadOnlyList<Cell>> rows, int headerRowIndex)
    {
        var belowRows = rows.Skip(headerRowIndex + 1).Take(StabilityWindow).ToList();

        if (belowRows.Count == 0)
        {
            return false;
        }

        var columnCount = belowRows.Max(row => row.Count);
        var hasDateColumn = false;
        var hasNumberColumn = false;

        for (var column = 0; column < columnCount; column++)
        {
            var cells = belowRows.Select(row => column < row.Count ? row[column] : Cell.Empty).Where(cell => !cell.IsEmpty).ToList();

            if (cells.Count == 0)
            {
                continue;
            }

            if (cells.Count(ContentHeuristics.LooksLikeDate) >= cells.Count * StabilityThreshold)
            {
                hasDateColumn = true;
            }

            if (cells.Count(ContentHeuristics.LooksLikeNumber) >= cells.Count * StabilityThreshold)
            {
                hasNumberColumn = true;
            }
        }

        return hasDateColumn && hasNumberColumn;
    }
}

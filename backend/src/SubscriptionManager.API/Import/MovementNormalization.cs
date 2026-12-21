// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>Spec 9.5's result: the movements that made it through, and how many rows were skipped.</summary>
public sealed record NormalizationResult(IReadOnlyList<Movement> Movements, int SkippedRows);

/// <summary>
/// Spec 9.5's remaining half — turning already-mapped rows (<see cref="ColumnMapping"/> from
/// mini-fase C) into <see cref="Movement"/>s, skipping the rows that aren't real movements.
/// </summary>
public static class MovementNormalization
{
    private static readonly string[] TotalsConceptPrefixes = ["saldo", "total"];

    public static NormalizationResult Normalize(IReadOnlyList<IReadOnlyList<Cell>> dataRows, ColumnMapping mapping)
    {
        // Day/month order is decided once per column (spec 9.5), same as ColumnDetection did
        // internally — ColumnMapping doesn't carry it (ImportProfile has no field for it
        // either: a saved profile always reapplies as day-first, the Spanish default).
        var dayMonthOrder = mapping.DateColumn is { } dateColumn
            ? DateParsing.DetermineDayMonthOrder(TextCellsAt(dataRows, dateColumn))
            : DayMonthOrder.DayFirst;

        var decimalSeparator = mapping.DecimalSeparator ?? ',';

        var movements = new List<Movement>();
        var skippedRows = 0;

        foreach (var row in dataRows)
        {
            if (row.All(cell => cell.IsEmpty))
            {
                skippedRows++;
                continue;
            }

            var date = mapping.DateColumn is { } dateIndex ? DateParsing.TryParseDate(CellAt(row, dateIndex), dayMonthOrder) : null;
            if (date is null)
            {
                skippedRows++;
                continue;
            }

            var amount = DetermineAmount(row, mapping, decimalSeparator);
            if (amount is null)
            {
                skippedRows++;
                continue;
            }

            var concept = mapping.ConceptColumn is { } conceptIndex ? CellAt(row, conceptIndex).Text.Trim() : string.Empty;
            var normalizedConcept = TextNormalization.Normalize(concept);

            if (TotalsConceptPrefixes.Any(normalizedConcept.StartsWith))
            {
                skippedRows++;
                continue;
            }

            movements.Add(new Movement(date.Value, concept, amount.Value));
        }

        return new NormalizationResult(movements, skippedRows);
    }

    /// <summary>
    /// Spec 9.5's "sin importe" check and spec 9.4's three amount shapes, in one place: a
    /// single signed <see cref="ColumnMapping.AmountColumn"/>; "importe = abono - cargo" when
    /// there are debit/credit columns instead (a missing side counts as zero, not a skip —
    /// only both sides missing means there's truly no amount); and, if a sign column was
    /// found, applying it to an amount that 9.4 already proved has no negatives of its own.
    /// </summary>
    private static decimal? DetermineAmount(IReadOnlyList<Cell> row, ColumnMapping mapping, char decimalSeparator)
    {
        if (mapping.AmountColumn is { } amountIndex)
        {
            var amount = AmountParsing.TryParseAmount(CellAt(row, amountIndex), decimalSeparator);
            if (amount is null)
            {
                return null;
            }

            if (mapping.SignColumn is { } signIndex && SignTokens.SignOf(CellAt(row, signIndex).Text) is { } sign)
            {
                return Math.Abs(amount.Value) * sign;
            }

            return amount;
        }

        if (mapping.DebitColumn is { } debitIndex && mapping.CreditColumn is { } creditIndex)
        {
            var debit = AmountParsing.TryParseAmount(CellAt(row, debitIndex), decimalSeparator);
            var credit = AmountParsing.TryParseAmount(CellAt(row, creditIndex), decimalSeparator);

            return debit is null && credit is null ? null : (credit ?? 0m) - (debit ?? 0m);
        }

        return null;
    }

    /// <summary>Spec 9.5: "si dos ficheros de la misma sesion se solapan, los movimientos identicos (misma fecha, importe y concepto normalizado) cuentan una vez."</summary>
    public static IReadOnlyList<Movement> Deduplicate(IEnumerable<Movement> movements)
    {
        var seen = new HashSet<(DateOnly Date, decimal Amount, string Concept)>();
        var result = new List<Movement>();

        foreach (var movement in movements)
        {
            if (seen.Add((movement.Date, movement.Amount, TextNormalization.Normalize(movement.Concept))))
            {
                result.Add(movement);
            }
        }

        return result;
    }

    private static Cell CellAt(IReadOnlyList<Cell> row, int index) => index < row.Count ? row[index] : Cell.Empty;

    private static IEnumerable<string> TextCellsAt(IReadOnlyList<IReadOnlyList<Cell>> dataRows, int columnIndex) =>
        dataRows.Select(row => CellAt(row, columnIndex)).Where(cell => cell.Number is null && cell.Date is null).Select(cell => cell.Text);
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.4 — "asignar las columnas": pure content-based detection of each column's role.
/// Header text (<paramref name="headerRow"/> throughout) is only ever used to break ties
/// between candidates that are already equally valid by content, exactly as 9.4 prescribes
/// ("los nombres de las cabeceras solo ayudan a desempatar").
/// </summary>
public static class ColumnDetection
{
    private const double ContentThreshold = 0.9;
    private const decimal BalanceTolerance = 0.01m;

    public static ColumnMapping Detect(IReadOnlyList<IReadOnlyList<Cell>> dataRows, IReadOnlyList<Cell>? headerRow = null)
    {
        var columnCount = Math.Max(dataRows.Count == 0 ? 0 : dataRows.Max(row => row.Count), headerRow?.Count ?? 0);
        var columns = Enumerable.Range(0, columnCount).Select(index => BuildColumn(dataRows, index)).ToList();

        // A completely blank row (a spacer between statement sections, say) isn't a transaction
        // missing its amount — it's not a row at all. Measuring the Importe "fill ratio" against
        // every row would wrongly penalize the real amount column whenever one of these turns
        // up; measuring it against only the non-blank rows doesn't.
        var nonBlankRowCount = dataRows.Count(row => row.Any(cell => !cell.IsEmpty));

        var (dateColumn, dateAmbiguous, dateFormat) = DetectDateColumn(columns, headerRow);

        // The date column never doubles as a numeric role — excluding it up front also avoids
        // AmountParsing's currency-symbol stripping turning "01/02/2026" into the spurious
        // number "01022026" and confusing the numeric heuristics below.
        var numericCandidateColumns = columns.Where(column => column.Index != dateColumn).ToList();

        var (balanceColumn, amountHintFromBalance) = DetectBalanceColumn(numericCandidateColumns);
        var (amountColumn, amountAmbiguous, amountSeparator) = DetectAmountColumn(numericCandidateColumns, balanceColumn, amountHintFromBalance, nonBlankRowCount);

        int? debitColumn = null, creditColumn = null;
        var debitCreditAmbiguous = false;
        char? debitCreditSeparator = null;

        if (amountColumn is null)
        {
            (debitColumn, creditColumn, debitCreditAmbiguous, debitCreditSeparator) = DetectDebitCreditColumns(numericCandidateColumns, columns, balanceColumn, headerRow);
        }

        var decimalSeparator = amountSeparator ?? debitCreditSeparator;
        var signColumn = DetectSignColumn(columns, amountColumn, decimalSeparator ?? ',');

        var usedColumns = new HashSet<int?> { dateColumn, amountColumn, debitColumn, creditColumn, balanceColumn, signColumn };
        var (conceptColumn, conceptAmbiguous) = DetectConceptColumn(columns, usedColumns);

        var hasAmount = amountColumn is not null;
        var hasDebitAndCredit = debitColumn is not null && creditColumn is not null;

        var unambiguousCore =
            dateColumn is not null && !dateAmbiguous
            && conceptColumn is not null && !conceptAmbiguous
            && ((hasAmount && !amountAmbiguous) || (hasDebitAndCredit && !debitCreditAmbiguous));

        var confidence = unambiguousCore ? ImportConfidence.High : ImportConfidence.Low;

        return new ColumnMapping(
            dateColumn, conceptColumn, amountColumn, debitColumn, creditColumn, signColumn, dateFormat, decimalSeparator, confidence);
    }

    private sealed record ColumnData(int Index, IReadOnlyList<Cell> Cells)
    {
        public IReadOnlyList<Cell> NonEmpty { get; } = Cells.Where(cell => !cell.IsEmpty).ToList();
    }

    private static ColumnData BuildColumn(IReadOnlyList<IReadOnlyList<Cell>> dataRows, int index) =>
        new(index, dataRows.Select(row => index < row.Count ? row[index] : Cell.Empty).ToList());

    /// <summary>
    /// Spec 9.4: "al menos el 90% de las celdas no vacias se leen como fecha". With more than
    /// one such column, prefers one hinting "operacion" in its header; absent a hint, the
    /// first. Either way, more than one candidate counts as "elegido entre candidatos
    /// parecidos" — ambiguous, per 9.4's confidence rule.
    /// </summary>
    private static (int? Column, bool Ambiguous, string? Format) DetectDateColumn(IReadOnlyList<ColumnData> columns, IReadOnlyList<Cell>? headerRow)
    {
        var candidates = new List<(int Index, DayMonthOrder Order)>();

        foreach (var column in columns)
        {
            var nonEmpty = column.NonEmpty;
            if (nonEmpty.Count == 0)
            {
                continue;
            }

            var order = DateParsing.DetermineDayMonthOrder(TextCellsOf(nonEmpty));
            var successCount = nonEmpty.Count(cell => DateParsing.TryParseDate(cell, order) is not null);

            if (successCount >= Math.Ceiling(nonEmpty.Count * ContentThreshold))
            {
                candidates.Add((column.Index, order));
            }
        }

        if (candidates.Count == 0)
        {
            return (null, false, null);
        }

        var chosen = candidates[0];

        if (candidates.Count > 1 && headerRow is not null)
        {
            var withHint = candidates.Where(candidate => candidate.Index < headerRow.Count && ColumnSynonyms.MatchesOperationDateHint(headerRow[candidate.Index].Text)).ToList();

            if (withHint.Count > 0)
            {
                chosen = withHint[0];
            }
        }

        var format = DetermineDateFormat(TextCellsOf(columns[chosen.Index].NonEmpty));

        return (chosen.Index, candidates.Count > 1, format);
    }

    /// <summary>Spec 9.5's six text shapes, recognized by separator and year length — used only to remember which one a column uses, never to parse (that's <see cref="DateParsing"/>'s job).</summary>
    private static string? DetermineDateFormat(IEnumerable<string> texts)
    {
        foreach (var text in texts)
        {
            var datePart = text.Trim().Split(' ', 2)[0];
            if (datePart.Length == 0)
            {
                continue;
            }

            foreach (var isoSeparator in new[] { '-', '/' })
            {
                var isoParts = datePart.Split(isoSeparator);
                if (isoParts.Length == 3 && isoParts[0].Length == 4)
                {
                    return isoSeparator == '-' ? "yyyy-MM-dd" : "yyyy/MM/dd";
                }
            }

            foreach (var separator in new[] { '/', '-', '.' })
            {
                var parts = datePart.Split(separator);
                if (parts.Length != 3)
                {
                    continue;
                }

                if (parts[2].Length == 4)
                {
                    return separator switch { '/' => "dd/MM/yyyy", '-' => "dd-MM-yyyy", '.' => "dd.MM.yyyy", _ => null };
                }

                if (parts[2].Length == 2 && separator == '/')
                {
                    return "dd/MM/yy";
                }
            }
        }

        return null;
    }

    /// <summary>Spec 9.4: "el saldo cumple que saldo[i] ≈ saldo[i−1] + importe[i]", tried in both row-order directions. The matched "otra" column is handed back so <see cref="DetectAmountColumn"/> accepts it even without decimals/mixed signs of its own.</summary>
    private static (int? BalanceColumn, int? AmountColumn) DetectBalanceColumn(IReadOnlyList<ColumnData> columns)
    {
        var numericColumns = columns.Where(IsNumericColumn).ToList();

        foreach (var balanceCandidate in numericColumns)
        {
            foreach (var amountCandidate in numericColumns)
            {
                if (balanceCandidate.Index == amountCandidate.Index)
                {
                    continue;
                }

                if (SatisfiesBalanceRelation(balanceCandidate, amountCandidate, reversed: false)
                    || SatisfiesBalanceRelation(balanceCandidate, amountCandidate, reversed: true))
                {
                    return (balanceCandidate.Index, amountCandidate.Index);
                }
            }
        }

        return (null, null);
    }

    private static bool IsNumericColumn(ColumnData column)
    {
        var nonEmpty = column.NonEmpty;
        if (nonEmpty.Count == 0)
        {
            return false;
        }

        var separator = AmountParsing.DetermineDecimalSeparator(TextCellsOf(nonEmpty));
        var successCount = nonEmpty.Count(cell => AmountParsing.TryParseAmount(cell, separator) is not null);

        return successCount >= Math.Ceiling(nonEmpty.Count * ContentThreshold);
    }

    private static bool SatisfiesBalanceRelation(ColumnData balanceColumn, ColumnData amountColumn, bool reversed)
    {
        var balanceSeparator = AmountParsing.DetermineDecimalSeparator(TextCellsOf(balanceColumn.NonEmpty));
        var amountSeparator = AmountParsing.DetermineDecimalSeparator(TextCellsOf(amountColumn.NonEmpty));

        var rowIndexes = Enumerable.Range(0, balanceColumn.Cells.Count).ToList();
        if (reversed)
        {
            rowIndexes.Reverse();
        }

        decimal? previousBalance = null;
        var comparisons = 0;
        var matches = 0;

        foreach (var rowIndex in rowIndexes)
        {
            var balance = AmountParsing.TryParseAmount(balanceColumn.Cells[rowIndex], balanceSeparator);
            var amount = AmountParsing.TryParseAmount(amountColumn.Cells[rowIndex], amountSeparator);

            if (balance is not null && amount is not null && previousBalance is not null)
            {
                comparisons++;
                if (Math.Abs(previousBalance.Value + amount.Value - balance.Value) <= BalanceTolerance)
                {
                    matches++;
                }
            }

            if (balance is not null)
            {
                previousBalance = balance;
            }
        }

        return comparisons > 0 && matches >= Math.Ceiling(comparisons * ContentThreshold);
    }

    /// <summary>Spec 9.4: "columna numerica, con al menos el 90% de celdas numericas, con decimales y mezclando signos." A column the balance check already proved is the amount counts regardless of its own decimals/signs.</summary>
    private static (int? Column, bool Ambiguous, char? DecimalSeparator) DetectAmountColumn(
        IReadOnlyList<ColumnData> columns, int? balanceColumn, int? amountHintFromBalance, int nonBlankRowCount)
    {
        var candidates = new List<int>();

        foreach (var column in columns)
        {
            if (column.Index == balanceColumn)
            {
                continue;
            }

            var nonEmpty = column.NonEmpty;
            if (nonEmpty.Count == 0)
            {
                continue;
            }

            var separator = AmountParsing.DetermineDecimalSeparator(TextCellsOf(nonEmpty));
            var values = nonEmpty.Select(cell => AmountParsing.TryParseAmount(cell, separator)).Where(value => value is not null).Select(value => value!.Value).ToList();

            // Ratio against every non-blank row, not just this column's own non-empty cells: a
            // real Importe column has a value for (almost) every movement. A column only
            // half-filled because it's one side of a Cargo/Abono split must fail this, or it'd
            // wrongly be picked as a standalone amount before DetectDebitCreditColumns ever
            // runs — but a row that's blank in every column (a spacer, not a transaction) must
            // not count against it either.
            var numericRatioOk = values.Count >= Math.Ceiling(nonBlankRowCount * ContentThreshold);
            var hasDecimals = values.Any(value => value != Math.Truncate(value));
            var isBalanceProven = column.Index == amountHintFromBalance;

            // "con decimales y mezclando signos" describes the typical statement, where the
            // sign is baked into the number — but 9.4 also covers the all-positive case with a
            // separate D/H-style sign column (DetectSignColumn), so mixed signs can't be a hard
            // requirement here. Decimals (ruling out an integer reference/ID column) still are.
            if (numericRatioOk && (isBalanceProven || hasDecimals))
            {
                candidates.Add(column.Index);
            }
        }

        if (candidates.Count == 0)
        {
            return (null, false, null);
        }

        var chosen = candidates[0];
        var chosenColumn = columns.First(column => column.Index == chosen);
        var chosenSeparator = AmountParsing.DetermineDecimalSeparator(TextCellsOf(chosenColumn.NonEmpty));

        return (chosen, candidates.Count > 1, chosenSeparator);
    }

    /// <summary>Spec 9.4: "dos columnas numericas en las que, en al menos el 90% de las filas, hay exactamente una llena." Header synonyms decide which of the pair is debit and which is credit; absent a hint, the leftmost is treated as debit.</summary>
    private static (int? Debit, int? Credit, bool Ambiguous, char? DecimalSeparator) DetectDebitCreditColumns(
        IReadOnlyList<ColumnData> numericCandidateColumns, IReadOnlyList<ColumnData> allColumns, int? balanceColumn, IReadOnlyList<Cell>? headerRow)
    {
        var numericColumns = numericCandidateColumns.Where(column => column.Index != balanceColumn && IsNumericColumn(column)).ToList();
        var pairs = new List<(int First, int Second)>();

        foreach (var first in numericColumns)
        {
            foreach (var second in numericColumns)
            {
                if (first.Index >= second.Index)
                {
                    continue;
                }

                if (IsExclusivePair(first, second))
                {
                    pairs.Add((first.Index, second.Index));
                }
            }
        }

        if (pairs.Count == 0)
        {
            return (null, null, false, null);
        }

        var (debit, credit) = pairs[0];

        if (headerRow is not null && debit < headerRow.Count && credit < headerRow.Count
            && ColumnSynonyms.Matches(ImportField.Credit, headerRow[debit].Text) && ColumnSynonyms.Matches(ImportField.Debit, headerRow[credit].Text))
        {
            (debit, credit) = (credit, debit);
        }

        var debitColumn = allColumns.First(column => column.Index == debit);
        var creditColumn = allColumns.First(column => column.Index == credit);
        var separator = AmountParsing.DetermineDecimalSeparator(TextCellsOf(debitColumn.NonEmpty.Concat(creditColumn.NonEmpty).ToList()));

        return (debit, credit, pairs.Count > 1, separator);
    }

    private static bool IsExclusivePair(ColumnData first, ColumnData second)
    {
        var rowCount = first.Cells.Count;
        var eitherFilledRows = 0;
        var exactlyOneFilledRows = 0;

        for (var row = 0; row < rowCount; row++)
        {
            var firstFilled = !first.Cells[row].IsEmpty;
            var secondFilled = !second.Cells[row].IsEmpty;

            if (!firstFilled && !secondFilled)
            {
                continue;
            }

            eitherFilledRows++;
            if (firstFilled != secondFilled)
            {
                exactlyOneFilledRows++;
            }
        }

        return eitherFilledRows > 0 && exactlyOneFilledRows >= Math.Ceiling(eitherFilledRows * ContentThreshold);
    }

    /// <summary>Spec 9.4: "si el importe no tiene negativos y hay una columna con valores tipo D/H..., esa columna da el signo." Requires the whole column to be exactly those two tokens — anything else disqualifies it.</summary>
    private static int? DetectSignColumn(IReadOnlyList<ColumnData> columns, int? amountColumn, char decimalSeparator)
    {
        if (amountColumn is null)
        {
            return null;
        }

        var amountValues = columns[amountColumn.Value].NonEmpty
            .Select(cell => AmountParsing.TryParseAmount(cell, decimalSeparator))
            .Where(value => value is not null)
            .Select(value => value!.Value)
            .ToList();

        if (amountValues.Count == 0 || amountValues.Any(value => value < 0))
        {
            return null;
        }

        foreach (var column in columns)
        {
            if (column.Index == amountColumn)
            {
                continue;
            }

            var nonEmpty = column.NonEmpty;
            if (nonEmpty.Count == 0)
            {
                continue;
            }

            var normalizedValues = nonEmpty.Select(cell => TextNormalization.Normalize(cell.Text)).ToHashSet();

            if (SignTokens.IsKnownPair(normalizedValues))
            {
                return column.Index;
            }
        }

        return null;
    }

    /// <summary>Spec 9.4: "la columna de texto con mas valores distintos y mayor longitud media." More than one text column left over counts as a choice among similar candidates — ambiguous.</summary>
    private static (int? Column, bool Ambiguous) DetectConceptColumn(IReadOnlyList<ColumnData> columns, HashSet<int?> usedColumns)
    {
        var candidates = new List<(int Index, int DistinctCount, double AverageLength)>();

        foreach (var column in columns)
        {
            if (usedColumns.Contains(column.Index))
            {
                continue;
            }

            var nonEmpty = column.NonEmpty;
            if (nonEmpty.Count == 0)
            {
                continue;
            }

            var textCellCount = nonEmpty.Count(ContentHeuristics.LooksLikeText);
            if (textCellCount * 2 <= nonEmpty.Count)
            {
                continue;
            }

            var texts = nonEmpty.Select(cell => cell.Text).ToList();
            candidates.Add((column.Index, texts.Distinct().Count(), texts.Average(text => text.Length)));
        }

        if (candidates.Count == 0)
        {
            return (null, false);
        }

        var best = candidates.OrderByDescending(candidate => candidate.DistinctCount).ThenByDescending(candidate => candidate.AverageLength).First();

        return (best.Index, candidates.Count > 1);
    }

    /// <summary>Plain-text cell values only — Excel-typed number/date cells have no text shape to read a format or separator from.</summary>
    private static IEnumerable<string> TextCellsOf(IEnumerable<Cell> cells) => cells.Where(cell => cell.Number is null && cell.Date is null).Select(cell => cell.Text);
}

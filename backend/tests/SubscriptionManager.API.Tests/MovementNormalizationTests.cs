// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="MovementNormalization"/> (spec 9.5's skipped-rows and deduplication rules).</summary>
public class MovementNormalizationTests
{
    private static Cell Text(string value) => new(value);

    private static IReadOnlyList<Cell> Row(params string[] texts) => texts.Select(Text).ToList();

    private static readonly ColumnMapping AmountMapping = new(
        DateColumn: 0, ConceptColumn: 1, AmountColumn: 2, DebitColumn: null, CreditColumn: null, SignColumn: null,
        DateFormat: "dd/MM/yyyy", DecimalSeparator: ',', Confidence: ImportConfidence.High);

    [Fact]
    public void Normalize_ProducesAMovementPerRealMovementRow()
    {
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "SUPERMERCADO", "-45,20"),
            Row("03/02/2026", "NOMINA", "1500,00"),
        };

        var result = MovementNormalization.Normalize(rows, AmountMapping);

        Assert.Equal(2, result.Movements.Count);
        Assert.Equal(0, result.SkippedRows);
        Assert.Equal(new DateOnly(2026, 2, 1), result.Movements[0].Date);
        Assert.Equal("SUPERMERCADO", result.Movements[0].Concept);
        Assert.Equal(-45.20m, result.Movements[0].Amount);
    }

    [Fact]
    public void Normalize_SkipsACompletelyEmptyRow()
    {
        var rows = new List<IReadOnlyList<Cell>> { Row("", "", "") };

        var result = MovementNormalization.Normalize(rows, AmountMapping);

        Assert.Empty(result.Movements);
        Assert.Equal(1, result.SkippedRows);
    }

    [Fact]
    public void Normalize_SkipsARowWithoutAValidDate()
    {
        var rows = new List<IReadOnlyList<Cell>> { Row("no es una fecha", "SUPERMERCADO", "-45,20") };

        var result = MovementNormalization.Normalize(rows, AmountMapping);

        Assert.Empty(result.Movements);
        Assert.Equal(1, result.SkippedRows);
    }

    [Fact]
    public void Normalize_SkipsARowWithoutAValidAmount()
    {
        var rows = new List<IReadOnlyList<Cell>> { Row("01/02/2026", "SUPERMERCADO", "n/d") };

        var result = MovementNormalization.Normalize(rows, AmountMapping);

        Assert.Empty(result.Movements);
        Assert.Equal(1, result.SkippedRows);
    }

    [Theory]
    [InlineData("SALDO ANTERIOR")]
    [InlineData("Saldo al dia")]
    [InlineData("TOTAL MOVIMIENTOS")]
    [InlineData("total")]
    public void Normalize_SkipsTotalsAndBalanceRows(string concept)
    {
        var rows = new List<IReadOnlyList<Cell>> { Row("01/02/2026", concept, "1000,00") };

        var result = MovementNormalization.Normalize(rows, AmountMapping);

        Assert.Empty(result.Movements);
        Assert.Equal(1, result.SkippedRows);
    }

    [Fact]
    public void Normalize_ComputesAmountAsCreditMinusDebit_ForDebitCreditColumns()
    {
        var mapping = new ColumnMapping(0, 1, null, DebitColumn: 2, CreditColumn: 3, null, "dd/MM/yyyy", ',', ImportConfidence.High);
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "SUPERMERCADO", "45,20", ""),
            Row("03/02/2026", "NOMINA", "", "1500,00"),
        };

        var result = MovementNormalization.Normalize(rows, mapping);

        Assert.Equal(-45.20m, result.Movements[0].Amount);
        Assert.Equal(1500.00m, result.Movements[1].Amount);
    }

    [Fact]
    public void Normalize_SkipsARow_WhenBothDebitAndCreditAreMissing()
    {
        var mapping = new ColumnMapping(0, 1, null, DebitColumn: 2, CreditColumn: 3, null, "dd/MM/yyyy", ',', ImportConfidence.High);
        var rows = new List<IReadOnlyList<Cell>> { Row("01/02/2026", "SUPERMERCADO", "", "") };

        var result = MovementNormalization.Normalize(rows, mapping);

        Assert.Empty(result.Movements);
        Assert.Equal(1, result.SkippedRows);
    }

    [Fact]
    public void Normalize_AppliesTheSignColumn_ToAnUnsignedAmount()
    {
        var mapping = new ColumnMapping(0, 1, AmountColumn: 2, null, null, SignColumn: 3, "dd/MM/yyyy", ',', ImportConfidence.High);
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "SUPERMERCADO", "45,20", "D"),
            Row("03/02/2026", "NOMINA", "1500,00", "H"),
        };

        var result = MovementNormalization.Normalize(rows, mapping);

        Assert.Equal(-45.20m, result.Movements[0].Amount);
        Assert.Equal(1500.00m, result.Movements[1].Amount);
    }

    [Fact]
    public void Deduplicate_CollapsesIdenticalMovements_AcrossFiles()
    {
        var fileOne = new[] { new Movement(new DateOnly(2026, 2, 1), "SUPERMERCADO", -45.20m), new Movement(new DateOnly(2026, 2, 3), "NOMINA", 1500.00m) };
        var fileTwo = new[] { new Movement(new DateOnly(2026, 2, 1), "  supermercado  ", -45.20m), new Movement(new DateOnly(2026, 2, 5), "LUZ", -60.00m) };

        var result = MovementNormalization.Deduplicate(fileOne.Concat(fileTwo));

        Assert.Equal(3, result.Count);
        Assert.Contains(result, m => m.Concept == "NOMINA");
        Assert.Contains(result, m => m.Concept == "LUZ");
        Assert.Single(result, m => m.Date == new DateOnly(2026, 2, 1));
    }

    [Fact]
    public void Deduplicate_KeepsMovementsThatDifferOnlyByAmount()
    {
        var movements = new[] { new Movement(new DateOnly(2026, 2, 1), "BIZUM", -10.00m), new Movement(new DateOnly(2026, 2, 1), "BIZUM", -20.00m) };

        var result = MovementNormalization.Deduplicate(movements);

        Assert.Equal(2, result.Count);
    }
}

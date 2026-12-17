// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="ColumnDetection"/> (spec 9.4).</summary>
public class ColumnDetectionTests
{
    private static Cell Text(string value) => new(value);

    private static IReadOnlyList<Cell> Row(params string[] texts) => texts.Select(Text).ToList();

    [Fact]
    public void Detect_AssignsDateConceptAndAmount_WithHighConfidence_ForAnUnambiguousStatement()
    {
        var header = Row("Fecha", "Concepto", "Importe");
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "SUPERMERCADO", "-45,20"),
            Row("03/02/2026", "NOMINA", "1500,00"),
            Row("05/02/2026", "LUZ", "-60,00"),
            Row("07/02/2026", "GAS", "-30,00"),
        };

        var mapping = ColumnDetection.Detect(rows, header);

        Assert.Equal(0, mapping.DateColumn);
        Assert.Equal(1, mapping.ConceptColumn);
        Assert.Equal(2, mapping.AmountColumn);
        Assert.Null(mapping.DebitColumn);
        Assert.Null(mapping.CreditColumn);
        Assert.Equal(ImportConfidence.High, mapping.Confidence);
        Assert.False(mapping.NeedsConfirmation);
        Assert.Equal(',', mapping.DecimalSeparator);
        Assert.Equal("dd/MM/yyyy", mapping.DateFormat);
    }

    [Fact]
    public void Detect_WorksWithoutAHeader_UsingContentOnly()
    {
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "SUPERMERCADO", "-45,20"),
            Row("03/02/2026", "NOMINA", "1500,00"),
            Row("05/02/2026", "LUZ", "-60,00"),
            Row("07/02/2026", "GAS", "-30,00"),
        };

        var mapping = ColumnDetection.Detect(rows, headerRow: null);

        Assert.Equal(0, mapping.DateColumn);
        Assert.Equal(1, mapping.ConceptColumn);
        Assert.Equal(2, mapping.AmountColumn);
        Assert.Equal(ImportConfidence.High, mapping.Confidence);
    }

    [Fact]
    public void Detect_PrefersTheOperationDateColumn_OverTheValueDateColumn_WhenBothExist()
    {
        var header = Row("Fecha Valor", "Fecha Operación", "Concepto", "Importe");
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("02/02/2026", "01/02/2026", "SUPERMERCADO", "-45,20"),
            Row("04/02/2026", "03/02/2026", "NOMINA", "1500,00"),
            Row("06/02/2026", "05/02/2026", "LUZ", "-60,00"),
            Row("08/02/2026", "07/02/2026", "GAS", "-30,00"),
        };

        var mapping = ColumnDetection.Detect(rows, header);

        Assert.Equal(1, mapping.DateColumn); // "Fecha Operación", not the leftmost "Fecha Valor"
    }

    [Fact]
    public void Detect_DistinguishesBalanceFromAmount_ByTheReconciliationRelation()
    {
        var header = Row("Fecha", "Concepto", "Importe", "Saldo");
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "SALDO INICIAL", "0,00", "1000,00"),
            Row("02/02/2026", "SUPERMERCADO", "-45,20", "954,80"),
            Row("03/02/2026", "NOMINA", "1500,00", "2454,80"),
            Row("05/02/2026", "LUZ", "-60,00", "2394,80"),
        };

        var mapping = ColumnDetection.Detect(rows, header);

        Assert.Equal(2, mapping.AmountColumn);
        Assert.NotEqual(3, mapping.AmountColumn); // the balance column must never be picked as the amount
    }

    [Fact]
    public void Detect_FindsTheBalanceRelation_WhenRowsAreNewestFirst()
    {
        var header = Row("Fecha", "Concepto", "Importe", "Saldo");
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("05/02/2026", "LUZ", "-60,00", "2394,80"),
            Row("03/02/2026", "NOMINA", "1500,00", "2454,80"),
            Row("02/02/2026", "SUPERMERCADO", "-45,20", "954,80"),
            Row("01/02/2026", "SALDO INICIAL", "0,00", "1000,00"),
        };

        var mapping = ColumnDetection.Detect(rows, header);

        Assert.Equal(2, mapping.AmountColumn);
    }

    [Fact]
    public void Detect_AssignsDebitAndCreditColumns_WhenThereIsNoSingleAmountColumn()
    {
        var header = Row("Fecha", "Concepto", "Cargo", "Abono");
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "SUPERMERCADO", "45,20", ""),
            Row("03/02/2026", "NOMINA", "", "1500,00"),
            Row("05/02/2026", "LUZ", "60,00", ""),
            Row("07/02/2026", "GAS", "30,00", ""),
        };

        var mapping = ColumnDetection.Detect(rows, header);

        Assert.Null(mapping.AmountColumn);
        Assert.Equal(2, mapping.DebitColumn);
        Assert.Equal(3, mapping.CreditColumn);
        Assert.Equal(ImportConfidence.High, mapping.Confidence);
    }

    [Fact]
    public void Detect_SwapsDebitAndCredit_WhenHeaderOrderIsReversedFromColumnOrder()
    {
        var header = Row("Fecha", "Concepto", "Abono", "Cargo");
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "SUPERMERCADO", "", "45,20"),
            Row("03/02/2026", "NOMINA", "1500,00", ""),
            Row("05/02/2026", "LUZ", "", "60,00"),
            Row("07/02/2026", "GAS", "", "30,00"),
        };

        var mapping = ColumnDetection.Detect(rows, header);

        Assert.Equal(3, mapping.DebitColumn); // "Cargo"
        Assert.Equal(2, mapping.CreditColumn); // "Abono"
    }

    [Fact]
    public void Detect_UsesASignColumn_WhenTheAmountHasNoNegatives()
    {
        var header = Row("Fecha", "Concepto", "Importe", "D/H");
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "SUPERMERCADO", "45,20", "D"),
            Row("03/02/2026", "NOMINA", "1500,00", "H"),
            Row("05/02/2026", "LUZ", "60,00", "D"),
            Row("07/02/2026", "GAS", "30,00", "D"),
        };

        var mapping = ColumnDetection.Detect(rows, header);

        Assert.Equal(2, mapping.AmountColumn);
        Assert.Equal(3, mapping.SignColumn);
    }

    [Fact]
    public void Detect_PicksTheConceptColumn_WithMoreDistinctValuesAndLongerText_WhenSeveralTextColumnsExist()
    {
        var header = Row("Fecha", "Categoria", "Concepto", "Importe");
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "Gastos", "COMPRA SUPERMERCADO EL ARBOL", "-45,20"),
            Row("03/02/2026", "Ingresos", "TRANSFERENCIA NOMINA EMPRESA SA", "1500,00"),
            Row("05/02/2026", "Gastos", "RECIBO ELECTRICIDAD IBERDROLA", "-60,00"),
            Row("07/02/2026", "Gastos", "RECIBO GAS NATURAL", "-30,00"),
        };

        var mapping = ColumnDetection.Detect(rows, header);

        Assert.Equal(2, mapping.ConceptColumn);
    }

    [Fact]
    public void Detect_HasLowConfidence_WhenNoDateColumnIsFound()
    {
        var header = Row("Ref", "Concepto", "Importe");
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("A1", "SUPERMERCADO", "-45,20"),
            Row("A2", "NOMINA", "1500,00"),
            Row("A3", "LUZ", "-60,00"),
        };

        var mapping = ColumnDetection.Detect(rows, header);

        Assert.Null(mapping.DateColumn);
        Assert.Equal(ImportConfidence.Low, mapping.Confidence);
        Assert.True(mapping.NeedsConfirmation);
    }

    [Fact]
    public void Detect_IsAmbiguousAndLowConfidence_WhenTwoColumnsEquallyLookLikeDates_WithNoHeaderHint()
    {
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "02/02/2026", "SUPERMERCADO", "-45,20"),
            Row("03/02/2026", "04/02/2026", "NOMINA", "1500,00"),
            Row("05/02/2026", "06/02/2026", "LUZ", "-60,00"),
        };

        var mapping = ColumnDetection.Detect(rows, headerRow: null);

        Assert.Equal(0, mapping.DateColumn); // leftmost, with no hint to break the tie
        Assert.Equal(ImportConfidence.Low, mapping.Confidence);
    }

    [Fact]
    public void Detect_DeterminesDecimalSeparatorFromTheAmountColumn()
    {
        var header = Row("Fecha", "Concepto", "Importe");
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "SUPERMERCADO", "-45.20"),
            Row("03/02/2026", "NOMINA", "1500.00"),
            Row("05/02/2026", "LUZ", "-60.00"),
        };

        var mapping = ColumnDetection.Detect(rows, header);

        Assert.Equal('.', mapping.DecimalSeparator);
    }
}

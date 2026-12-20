// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text;
using ClosedXML.Excel;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="FileAnalysis"/> (mini-fase G1's composition root over spec 9.2-9.5).</summary>
public class FileAnalysisTests
{
    private const string SampleCsv = "Fecha;Concepto;Importe\n01/02/2026;SUPERMERCADO;-45,20\n03/02/2026;NOMINA;1500,00\n05/02/2026;LUZ;-60,00\n";

    private static byte[] Csv(string text = SampleCsv) => Encoding.UTF8.GetBytes(text);

    [Fact]
    public void Analyze_ReadsACsvFile_AndDetectsHeaderColumnsAndMovements()
    {
        var result = FileAnalysis.Analyze(Csv(), savedProfiles: []);

        Assert.Equal(["Fecha", "Concepto", "Importe"], result.Columns);
        Assert.Equal(0, result.Mapping.DateColumn);
        Assert.Equal(1, result.Mapping.ConceptColumn);
        Assert.Equal(2, result.Mapping.AmountColumn);
        Assert.False(result.UsedSavedProfile);
        Assert.Equal(3, result.Movements.Count);
        Assert.Equal(0, result.SkippedRows);
        Assert.Equal(new DateOnly(2026, 2, 1), result.DateFrom);
        Assert.Equal(new DateOnly(2026, 2, 5), result.DateTo);
        Assert.True(result.SampleRows.Count <= 5);
    }

    [Fact]
    public void Analyze_UsesASavedProfile_WhenTheHeaderSignatureMatches()
    {
        var signature = HeaderSignature.Compute([new Cell("Fecha"), new Cell("Concepto"), new Cell("Importe")]);
        var profile = new ImportProfile(signature, dateColumn: 2, conceptColumn: 1, amountColumn: 0); // deliberately different from content detection

        var result = FileAnalysis.Analyze(Csv(), savedProfiles: [profile]);

        Assert.True(result.UsedSavedProfile);
        Assert.Equal(2, result.Mapping.DateColumn);
        Assert.Equal(0, result.Mapping.AmountColumn);
    }

    [Fact]
    public void Analyze_PrefersAnExplicitMappingOverride_OverASavedProfile()
    {
        var signature = HeaderSignature.Compute([new Cell("Fecha"), new Cell("Concepto"), new Cell("Importe")]);
        var profile = new ImportProfile(signature, dateColumn: 2, conceptColumn: 1, amountColumn: 0);
        var overrideMapping = new ColumnMapping(0, 1, 2, null, null, null, null, ',', ImportConfidence.High);

        var result = FileAnalysis.Analyze(Csv(), savedProfiles: [profile], mapping: overrideMapping);

        Assert.False(result.UsedSavedProfile);
        Assert.Equal(overrideMapping, result.Mapping);
    }

    [Fact]
    public void Analyze_DerivesTheDecimalSeparator_WhenAMappingOverrideDoesNotSpecifyOne()
    {
        const string dotSeparatedCsv = "Fecha;Concepto;Importe\n01/02/2026;SUPERMERCADO;-45.20\n03/02/2026;NOMINA;1500.00\n";
        var overrideMapping = new ColumnMapping(0, 1, 2, null, null, null, DateFormat: null, DecimalSeparator: null, ImportConfidence.High);

        var result = FileAnalysis.Analyze(Csv(dotSeparatedCsv), savedProfiles: [], mapping: overrideMapping);

        Assert.Equal('.', result.Mapping.DecimalSeparator);
        Assert.Equal(2, result.Movements.Count);
        Assert.Equal(-45.20m, result.Movements[0].Amount);
    }

    [Fact]
    public void Analyze_SkipsRowsAndCountsThem()
    {
        const string withTotals = "Fecha;Concepto;Importe\n01/02/2026;SUPERMERCADO;-45,20\n;;\n02/02/2026;SALDO ANTERIOR;1000,00\n";

        var result = FileAnalysis.Analyze(Csv(withTotals), savedProfiles: []);

        Assert.Single(result.Movements);
        Assert.Equal(2, result.SkippedRows);
    }

    [Fact]
    public void Analyze_SelectsTheSheetWithTheMostRowsAmongThoseWithADetectableHeader()
    {
        using var workbook = new XLWorkbook();

        var small = workbook.Worksheets.Add("Resumen");
        small.Cell(1, 1).Value = "Totales";
        small.Cell(2, 1).Value = "Algo";

        var big = workbook.Worksheets.Add("Movimientos");
        big.Cell(1, 1).Value = "Fecha";
        big.Cell(1, 2).Value = "Concepto";
        big.Cell(1, 3).Value = "Importe";
        big.Cell(2, 1).Value = new DateTime(2026, 2, 1);
        big.Cell(2, 2).Value = "SUPERMERCADO";
        big.Cell(2, 3).Value = -45.20;
        big.Cell(3, 1).Value = new DateTime(2026, 2, 3);
        big.Cell(3, 2).Value = "NOMINA";
        big.Cell(3, 3).Value = 1500.00;

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        var result = FileAnalysis.Analyze(stream.ToArray(), savedProfiles: []);

        Assert.Equal("Movimientos", result.SelectedSheetName);
        Assert.Equal(["Resumen", "Movimientos"], result.SheetNames);
    }

    [Fact]
    public void Analyze_HonorsAnExplicitSheetNameOverride()
    {
        using var workbook = new XLWorkbook();
        workbook.Worksheets.Add("Primera").Cell(1, 1).Value = "x";
        var second = workbook.Worksheets.Add("Segunda");
        second.Cell(1, 1).Value = "Fecha";
        second.Cell(1, 2).Value = "Concepto";
        second.Cell(1, 3).Value = "Importe";
        second.Cell(2, 1).Value = new DateTime(2026, 2, 1);
        second.Cell(2, 2).Value = "SUPERMERCADO";
        second.Cell(2, 3).Value = -45.20;

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        var result = FileAnalysis.Analyze(stream.ToArray(), savedProfiles: [], sheetName: "Segunda");

        Assert.Equal("Segunda", result.SelectedSheetName);
        Assert.Single(result.Movements);
    }

    [Fact]
    public void Analyze_ThrowsAClearError_ForASheetNameThatDoesNotExist()
    {
        var exception = Assert.Throws<ArgumentException>(() => FileAnalysis.Analyze(Csv(), savedProfiles: [], sheetName: "No existe"));
        Assert.Contains("No existe", exception.Message);
    }

    [Fact]
    public void Analyze_ReturnsNullDates_WhenThereAreNoMovements()
    {
        const string onlyTotals = "Fecha;Concepto;Importe\n01/02/2026;SALDO ANTERIOR;1000,00\n";

        var result = FileAnalysis.Analyze(Csv(onlyTotals), savedProfiles: []);

        Assert.Empty(result.Movements);
        Assert.Null(result.DateFrom);
        Assert.Null(result.DateTo);
    }
}

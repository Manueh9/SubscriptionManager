// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="HeaderDetection"/> (spec 9.3).</summary>
public class HeaderDetectionTests
{
    private static IReadOnlyList<Cell> Row(params string[] texts) => texts.Select(text => new Cell(text)).ToList();

    [Fact]
    public void Detect_SkipsPreambleRows_AndPicksTheRealHeader()
    {
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("Titular: Juan Perez"),
            Row("Cuenta: ES00 0000 0000 0000 0000"),
            Row("Fecha", "Concepto", "Importe"),
            Row("01/02/2026", "SUPERMERCADO", "-45,20"),
            Row("03/02/2026", "NOMINA", "1500,00"),
            Row("05/02/2026", "LUZ", "-60,00"),
        };

        var result = HeaderDetection.Detect(rows);

        Assert.Equal(2, result.HeaderRowIndex);
        Assert.Equal(3, result.DataStartRow);
    }

    [Fact]
    public void Detect_ReportsNoHeader_WhenEveryRowIsData()
    {
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("01/02/2026", "SUPERMERCADO", "-45,20"),
            Row("03/02/2026", "NOMINA", "1500,00"),
            Row("05/02/2026", "LUZ", "-60,00"),
        };

        var result = HeaderDetection.Detect(rows);

        Assert.Null(result.HeaderRowIndex);
        Assert.Equal(0, result.DataStartRow);
    }

    [Fact]
    public void Detect_ReportsNoHeader_ForACompletelyEmptyGrid()
    {
        var result = HeaderDetection.Detect(new List<IReadOnlyList<Cell>>());

        Assert.Null(result.HeaderRowIndex);
        Assert.Equal(0, result.DataStartRow);
    }

    [Fact]
    public void Detect_OnlyScansTheFirst30Rows()
    {
        var rows = new List<IReadOnlyList<Cell>>();
        for (var i = 0; i < 30; i++)
        {
            rows.Add(Row($"linea {i}"));
        }

        rows.Add(Row("Fecha", "Concepto", "Importe")); // row 30 — out of the scanned window
        rows.Add(Row("01/02/2026", "SUPERMERCADO", "-45,20"));
        rows.Add(Row("03/02/2026", "NOMINA", "1500,00"));

        var result = HeaderDetection.Detect(rows);

        Assert.NotEqual(30, result.HeaderRowIndex);
    }

    [Fact]
    public void Detect_PrefersTheRowWithSynonymMatches_OverAPlainTextRowWithNoDataBelow()
    {
        var rows = new List<IReadOnlyList<Cell>>
        {
            Row("Movimientos de la cuenta"),
            Row("Fecha", "Concepto", "Importe"),
            Row("01/02/2026", "SUPERMERCADO", "-45,20"),
            Row("03/02/2026", "NOMINA", "1500,00"),
        };

        var result = HeaderDetection.Detect(rows);

        Assert.Equal(1, result.HeaderRowIndex);
    }
}

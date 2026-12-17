// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text;
using ClosedXML.Excel;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="SpreadsheetReader"/> (spec 9.2).</summary>
public class SpreadsheetReaderTests
{
    [Fact]
    public void DetectFormat_ReturnsXlsx_ForTheZipSignature()
    {
        byte[] content = [0x50, 0x4B, 0x03, 0x04];

        Assert.Equal(SpreadsheetFormat.Xlsx, SpreadsheetReader.DetectFormat(content));
    }

    [Fact]
    public void DetectFormat_ReturnsXls_ForTheOleSignature()
    {
        byte[] content = [0xD0, 0xCF, 0x11, 0xE0, 0x00, 0x00];

        Assert.Equal(SpreadsheetFormat.Xls, SpreadsheetReader.DetectFormat(content));
    }

    [Fact]
    public void DetectFormat_ReturnsCsv_ForAnythingElse()
    {
        var content = Encoding.UTF8.GetBytes("fecha;concepto;importe\n");

        Assert.Equal(SpreadsheetFormat.Csv, SpreadsheetReader.DetectFormat(content));
    }

    [Theory]
    [InlineData("a;b;c\n1;2;3\n4;5;6\n", ';')]
    [InlineData("a,b,c\n1,2,3\n4,5,6\n", ',')]
    [InlineData("a\tb\tc\n1\t2\t3\n4\t5\t6\n", '\t')]
    [InlineData("a|b|c\n1|2|3\n4|5|6\n", '|')]
    public void DetectCsvDelimiter_PicksTheMostConsistentCandidate(string text, char expected) =>
        Assert.Equal(expected, SpreadsheetReader.DetectCsvDelimiter(text));

    [Fact]
    public void DetectCsvDelimiter_IgnoresDelimitersInsideQuotedFields()
    {
        // Every line has exactly one real semicolon-separated split — the commas inside the
        // quoted concept must not make the detector think comma is the real delimiter.
        var text = "fecha;concepto;importe\n01/01/2026;\"PAGO, VARIOS\";-10,00\n02/01/2026;\"OTRO, CONCEPTO\";-20,00\n";

        Assert.Equal(';', SpreadsheetReader.DetectCsvDelimiter(text));
    }

    [Fact]
    public void DetectCsvDelimiter_DefaultsToComma_WhenNoCandidateEverSplitsAnything()
    {
        var text = "onlyoneword\nanotherword\n";

        Assert.Equal(',', SpreadsheetReader.DetectCsvDelimiter(text));
    }

    [Fact]
    public void CountFields_RespectsQuotes()
    {
        Assert.Equal(3, SpreadsheetReader.CountFields("\"a;b\";c;d", ';'));
    }

    [Fact]
    public void DetectCsvEncoding_RecognizesAUtf8Bom()
    {
        byte[] content = [0xEF, 0xBB, 0xBF, (byte)'a'];

        var encoding = SpreadsheetReader.DetectCsvEncoding(content, out var preambleLength);

        Assert.Equal(Encoding.UTF8, encoding);
        Assert.Equal(3, preambleLength);
    }

    [Fact]
    public void DetectCsvEncoding_FallsBackToWindows1252_ForInvalidUtf8Bytes()
    {
        // 0xF1 alone ('ñ' in Windows-1252) is never valid as the start of a UTF-8 sequence.
        byte[] content = [(byte)'N', 0xF1];

        var encoding = SpreadsheetReader.DetectCsvEncoding(content, out var preambleLength);

        Assert.Equal(0, preambleLength);
        Assert.Equal("Nñ", encoding.GetString(content));
    }

    [Fact]
    public void Read_ThrowsArgumentException_WhenTheFileIsOverTheSizeLimit()
    {
        var content = new byte[SpreadsheetReader.MaxFileSizeBytes + 1];

        Assert.Throws<ArgumentException>(() => SpreadsheetReader.Read(content));
    }

    [Fact]
    public void Read_ThrowsArgumentException_WhenTheRowCountIsOverTheLimit()
    {
        var text = string.Concat(Enumerable.Repeat("a,b\n", SpreadsheetReader.MaxRows + 1));
        var content = Encoding.UTF8.GetBytes(text);

        Assert.Throws<ArgumentException>(() => SpreadsheetReader.Read(content));
    }

    [Fact]
    public void Read_ParsesACsvFile_EndToEnd()
    {
        var text = "Fecha;Concepto;Importe\n02/11/2026;RECIBO ENDESA ENERGIA;-58,40\n";
        var content = Encoding.UTF8.GetBytes(text);

        var spreadsheet = SpreadsheetReader.Read(content);

        Assert.Equal(SpreadsheetFormat.Csv, spreadsheet.Format);
        var sheet = Assert.Single(spreadsheet.Sheets);
        Assert.Equal(2, sheet.Rows.Count);
        Assert.Equal(["Fecha", "Concepto", "Importe"], sheet.Rows[0].Select(cell => cell.Text));
        Assert.Equal("RECIBO ENDESA ENERGIA", sheet.Rows[1][1].Text);
        Assert.Null(sheet.Rows[1][1].Number); // CSV cells never carry a typed value, only text
    }

    [Fact]
    public void Read_ParsesACsvFile_WithWindows1252Content_AndNoBom()
    {
        var text = "Concepto\nCompañía Eléctrica\n";
        var content = Encoding.GetEncoding(1252).GetBytes(text);

        var spreadsheet = SpreadsheetReader.Read(content);

        Assert.Equal("Compañía Eléctrica", spreadsheet.Sheets[0].Rows[1][0].Text);
    }

    [Fact]
    public void Read_ParsesAnXlsxFile_EndToEnd_PreservingTypedCells()
    {
        using var workbook = new XLWorkbook();

        var movimientos = workbook.Worksheets.Add("Movimientos");
        movimientos.Cell(1, 1).Value = "Fecha";
        movimientos.Cell(1, 2).Value = "Concepto";
        movimientos.Cell(1, 3).Value = "Importe";
        movimientos.Cell(2, 1).Value = new DateTime(2026, 11, 2);
        movimientos.Cell(2, 2).Value = "RECIBO ENDESA ENERGIA";
        movimientos.Cell(2, 3).Value = -58.40;

        workbook.Worksheets.Add("Otra hoja").Cell(1, 1).Value = "x";

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        var spreadsheet = SpreadsheetReader.Read(stream.ToArray());

        Assert.Equal(SpreadsheetFormat.Xlsx, spreadsheet.Format);
        Assert.Equal(["Movimientos", "Otra hoja"], spreadsheet.Sheets.Select(sheet => sheet.Name));

        var dataRow = spreadsheet.Sheets[0].Rows[1];
        Assert.Equal(new DateTime(2026, 11, 2), dataRow[0].Date);
        Assert.Equal("RECIBO ENDESA ENERGIA", dataRow[1].Text);
        Assert.Equal(-58.40, dataRow[2].Number);
    }
}

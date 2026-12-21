// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Globalization;
using System.Text;
using CsvHelper.Configuration;
using CsvHelper;
using ExcelDataReader;

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.2 — turns a file's raw bytes into a <see cref="Spreadsheet"/>, a plain grid of
/// cells. Nothing here knows about dates, amounts, headers or columns yet (spec 9.3-9.5) —
/// this is purely "get the file's contents into one uniform shape", regardless of whether
/// it arrived as .xlsx, .xls or .csv.
/// </summary>
public static class SpreadsheetReader
{
    public const int MaxFileSizeBytes = 10 * 1024 * 1024;
    public const int MaxRows = 50_000;

    private static readonly char[] CsvDelimiterCandidates = [';', ',', '\t', '|'];

    /// <exception cref="ArgumentException">The file is over the size/row limit (spec 9.2's "error claro en español").</exception>
    public static Spreadsheet Read(byte[] content)
    {
        if (content.Length > MaxFileSizeBytes)
        {
            throw new ArgumentException($"El fichero supera el límite de {MaxFileSizeBytes / (1024 * 1024)} MB.");
        }

        var format = DetectFormat(content);
        var spreadsheet = format is SpreadsheetFormat.Csv ? ReadCsv(content) : ReadExcel(content, format);

        foreach (var sheet in spreadsheet.Sheets)
        {
            if (sheet.Rows.Count > MaxRows)
            {
                throw new ArgumentException($"El fichero supera el límite de {MaxRows:N0} filas.");
            }
        }

        return spreadsheet;
    }

    // Identified by content, not extension (spec 9.2): xlsx is a zip archive ("PK..."), xls
    // is an OLE compound file (the "D0 CF 11 E0" signature) — anything else is treated as CSV.
    internal static SpreadsheetFormat DetectFormat(byte[] content)
    {
        if (content.Length >= 2 && content[0] == 0x50 && content[1] == 0x4B)
        {
            return SpreadsheetFormat.Xlsx;
        }

        if (content.Length >= 4 && content[0] == 0xD0 && content[1] == 0xCF && content[2] == 0x11 && content[3] == 0xE0)
        {
            return SpreadsheetFormat.Xls;
        }

        return SpreadsheetFormat.Csv;
    }

    private static Spreadsheet ReadExcel(byte[] content, SpreadsheetFormat format)
    {
        using var stream = new MemoryStream(content);
        using var reader = ExcelReaderFactory.CreateReader(stream);
        var sheets = new List<SpreadsheetSheet>();

        do
        {
            var rows = new List<IReadOnlyList<Cell>>();

            while (reader.Read())
            {
                var row = new Cell[reader.FieldCount];

                for (var column = 0; column < reader.FieldCount; column++)
                {
                    row[column] = ReadExcelCell(reader, column);
                }

                rows.Add(row);
            }

            sheets.Add(new SpreadsheetSheet(reader.Name, rows));
        }
        while (reader.NextResult());

        return new Spreadsheet(format, sheets);
    }

    private static Cell ReadExcelCell(IExcelDataReader reader, int column)
    {
        if (reader.IsDBNull(column))
        {
            return Cell.Empty;
        }

        // ExcelDataReader already resolves a numeric cell formatted as a date into a real
        // DateTime (it reads the cell's number format, not just its raw value) — so there's
        // no OADate conversion to do by hand here, unlike a value arriving as plain text later.
        return reader.GetValue(column) switch
        {
            DateTime date => new Cell(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Date: date),
            double number => new Cell(number.ToString(CultureInfo.InvariantCulture), Number: number),
            var other => new Cell(other?.ToString() ?? string.Empty)
        };
    }

    private static Spreadsheet ReadCsv(byte[] content)
    {
        var encoding = DetectCsvEncoding(content, out var preambleLength);
        var text = encoding.GetString(content, preambleLength, content.Length - preambleLength);
        var delimiter = DetectCsvDelimiter(text);

        var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = delimiter.ToString(),
            HasHeaderRecord = false,
            BadDataFound = null,
            MissingFieldFound = null,
        };

        using var textReader = new StringReader(text);
        using var parser = new CsvParser(textReader, configuration);

        var rows = new List<IReadOnlyList<Cell>>();

        while (parser.Read())
        {
            var record = parser.Record ?? [];
            rows.Add(record.Select(field => field is null or "" ? Cell.Empty : new Cell(field)).ToList());
        }

        return new Spreadsheet(SpreadsheetFormat.Csv, [new SpreadsheetSheet(string.Empty, rows)]);
    }

    // Spec 9.2: "si hay BOM, la del BOM. Si no, prueba UTF-8 estricto y, si falla,
    // Windows-1252, que muchos bancos españoles usan."
    internal static Encoding DetectCsvEncoding(byte[] content, out int preambleLength)
    {
        foreach (var candidate in new[] { Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode, Encoding.UTF32 })
        {
            var preamble = candidate.GetPreamble();

            if (preamble.Length > 0 && content.AsSpan(0, Math.Min(preamble.Length, content.Length)).SequenceEqual(preamble))
            {
                preambleLength = preamble.Length;
                return candidate;
            }
        }

        preambleLength = 0;

        try
        {
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(content);
            return Encoding.UTF8;
        }
        catch (DecoderFallbackException)
        {
            return Encoding.GetEncoding(1252); // requires CodePagesEncodingProvider, registered by AssemblyInit
        }
    }

    // Spec 9.2: "detecta ;, ,, tabulador o | por la constancia del número de campos en las
    // primeras 20 líneas." The delimiter whose field count agrees most often across those
    // lines wins — a delimiter that never actually splits anything (every line comes back
    // as 1 field) can't win, no matter how "consistent" that lone count is.
    internal static char DetectCsvDelimiter(string text)
    {
        var lines = text.Split('\n').Where(line => line.Trim().Length > 0).Take(20).ToList();
        var best = ',';
        var bestAgreement = -1;

        foreach (var candidate in CsvDelimiterCandidates)
        {
            var counts = lines.Select(line => CountFields(line, candidate)).ToList();
            var mode = counts.GroupBy(count => count).OrderByDescending(group => group.Count()).FirstOrDefault();

            if (mode is null || mode.Key <= 1)
            {
                continue;
            }

            if (mode.Count() > bestAgreement)
            {
                bestAgreement = mode.Count();
                best = candidate;
            }
        }

        return best;
    }

    internal static int CountFields(string line, char delimiter)
    {
        var count = 1;
        var inQuotes = false;

        foreach (var c in line)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (c == delimiter && !inQuotes)
            {
                count++;
            }
        }

        return count;
    }
}

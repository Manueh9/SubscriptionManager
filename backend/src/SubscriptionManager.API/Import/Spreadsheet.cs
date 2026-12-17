// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>The three formats spec 9.2 reads, identified by content (magic bytes), not by filename extension.</summary>
public enum SpreadsheetFormat
{
    Xlsx,
    Xls,
    Csv
}

/// <summary>One worksheet's rows, as a grid of cells. A parsed CSV file always has exactly one of these, with an empty <see cref="Name"/>.</summary>
public sealed record SpreadsheetSheet(string Name, IReadOnlyList<IReadOnlyList<Cell>> Rows);

/// <summary>The result of <see cref="SpreadsheetReader.Read"/> — every sheet a workbook has, or the single implicit "sheet" a CSV file is.</summary>
public sealed record Spreadsheet(SpreadsheetFormat Format, IReadOnlyList<SpreadsheetSheet> Sheets);

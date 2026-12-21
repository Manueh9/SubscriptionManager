// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>
/// One cell of a parsed spreadsheet row (spec 9.2). <see cref="Number"/>/<see cref="Date"/>
/// are only ever set for Excel cells that were already typed that way in the workbook
/// itself ("las celdas numéricas y de fecha de Excel se conservan con su valor tipado para
/// el paso 9.5") — a CSV cell is always plain text, since CSV has no cell types of its own.
/// </summary>
public sealed record Cell(string Text, double? Number = null, DateTime? Date = null)
{
    public static readonly Cell Empty = new(string.Empty);

    public bool IsEmpty => Text.Length == 0 && Number is null && Date is null;
}

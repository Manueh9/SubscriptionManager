// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>
/// Loose, order/separator-agnostic "what kind of value is this" checks shared by
/// <see cref="HeaderDetection"/> and <see cref="ColumnDetection"/>. A CSV cell is always
/// plain text (<see cref="Cell"/>'s own doc), so "is this a text label" can only be answered
/// by content, not by typedness — trying both day/month orders and both decimal separators
/// is cheap and the real order/separator only matters once a column is actually confirmed.
/// </summary>
internal static class ContentHeuristics
{
    public static bool LooksLikeDate(Cell cell) =>
        DateParsing.TryParseDate(cell, DayMonthOrder.DayFirst) is not null || DateParsing.TryParseDate(cell, DayMonthOrder.MonthFirst) is not null;

    public static bool LooksLikeNumber(Cell cell) =>
        AmountParsing.TryParseAmount(cell, ',') is not null || AmountParsing.TryParseAmount(cell, '.') is not null;

    /// <summary>Not empty, and doesn't look like a date or a number — a plain text label.</summary>
    public static bool LooksLikeText(Cell cell) => !cell.IsEmpty && !LooksLikeDate(cell) && !LooksLikeNumber(cell);
}

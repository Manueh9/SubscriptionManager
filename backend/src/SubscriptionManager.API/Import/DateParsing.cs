// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.5 — how to read the first two numbers of an ambiguous date like "02/11/2026":
/// day-then-month (the Spanish default) or month-then-day. Decided once per column
/// (<see cref="DateParsing.DetermineDayMonthOrder"/>), never per cell.
/// </summary>
public enum DayMonthOrder
{
    DayFirst,
    MonthFirst
}

/// <summary>
/// Spec 9.5's date half — pure parsing, no I/O: given a <see cref="Cell"/> (or plain text)
/// and a day/month order already decided for its column, turn it into a <see cref="DateOnly"/>.
/// </summary>
public static class DateParsing
{
    private static readonly char[] AmbiguousSeparators = ['/', '-', '.'];
    private static readonly char[] IsoSeparators = ['-', '/'];

    /// <summary>
    /// Spec 9.5: an Excel-typed date cell is used as-is; a plain number is tried as an Excel
    /// serial date (<see cref="TryParseExcelSerialDate"/>); otherwise the cell's text is
    /// parsed with <paramref name="order"/> resolving any day/month ambiguity.
    /// </summary>
    public static DateOnly? TryParseDate(Cell cell, DayMonthOrder order)
    {
        if (cell.Date is { } date)
        {
            return DateOnly.FromDateTime(date);
        }

        if (cell.Number is { } number)
        {
            return TryParseExcelSerialDate(number);
        }

        return cell.Text.Length == 0 ? null : TryParseDateText(cell.Text, order);
    }

    /// <summary>Spec 9.5: "el número de serie: DateTime.FromOADate".</summary>
    public static DateOnly? TryParseExcelSerialDate(double serial)
    {
        try
        {
            return DateOnly.FromDateTime(DateTime.FromOADate(serial));
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// Spec 9.5's six text formats: "dd/MM/yyyy, dd-MM-yyyy, dd.MM.yyyy, dd/MM/yy,
    /// yyyy-MM-dd y yyyy/MM/dd, con o sin hora (la hora se ignora)". The "dd" shapes are
    /// really "two ambiguous numbers" — <paramref name="order"/> says which one is the day.
    /// </summary>
    public static DateOnly? TryParseDateText(string text, DayMonthOrder order)
    {
        // "Con o sin hora (la hora se ignora)" — keep only what's before the first space (a
        // date and a time are always separated by at least one, in every format spec 9.5 lists).
        var datePart = text.Trim().Split(' ', 2)[0];

        if (datePart.Length == 0)
        {
            return null;
        }

        if (TryParseIso(datePart, out var isoDate))
        {
            return isoDate;
        }

        foreach (var separator in AmbiguousSeparators)
        {
            var parts = datePart.Split(separator);

            // Spec 9.5 only lists the 2-digit year short form with '/', never '-' or '.'.
            if (parts.Length != 3 || (parts[2].Length != 2 && parts[2].Length != 4) || (parts[2].Length == 2 && separator != '/'))
            {
                continue;
            }

            if (!int.TryParse(parts[0], out var first) || !int.TryParse(parts[1], out var second) || !int.TryParse(parts[2], out var yearPart))
            {
                continue;
            }

            var year = parts[2].Length == 2 ? 2000 + yearPart : yearPart;
            var (day, month) = order == DayMonthOrder.DayFirst ? (first, second) : (second, first);

            if (TryCreateDate(year, month, day, out var date))
            {
                return date;
            }
        }

        return null;
    }

    /// <summary>
    /// Spec 9.5: "Si algún primer número es mayor que 12, es dd/MM. Si algún segundo número
    /// es mayor que 12, es MM/dd. Si no se puede saber, dd/MM." — scans every value in a
    /// column once; the first one that settles it wins.
    /// </summary>
    public static DayMonthOrder DetermineDayMonthOrder(IEnumerable<string> columnTexts)
    {
        foreach (var text in columnTexts)
        {
            var datePart = text.Trim().Split(' ', 2)[0];

            foreach (var separator in AmbiguousSeparators)
            {
                var parts = datePart.Split(separator);

                // A 4-digit leading part is a year (the unambiguous ISO shape) — skip it, it
                // says nothing about day/month order.
                if (parts.Length != 3 || parts[0].Length > 2 || !int.TryParse(parts[0], out var first) || !int.TryParse(parts[1], out var second))
                {
                    continue;
                }

                if (first > 12)
                {
                    return DayMonthOrder.DayFirst;
                }

                if (second > 12)
                {
                    return DayMonthOrder.MonthFirst;
                }
            }
        }

        return DayMonthOrder.DayFirst;
    }

    private static bool TryParseIso(string datePart, out DateOnly date)
    {
        foreach (var separator in IsoSeparators)
        {
            var parts = datePart.Split(separator);

            if (parts.Length == 3 && parts[0].Length == 4
                && int.TryParse(parts[0], out var year) && int.TryParse(parts[1], out var month) && int.TryParse(parts[2], out var day)
                && TryCreateDate(year, month, day, out date))
            {
                return true;
            }
        }

        date = default;
        return false;
    }

    private static bool TryCreateDate(int year, int month, int day, out DateOnly date)
    {
        if (month is >= 1 and <= 12)
        {
            try
            {
                date = new DateOnly(year, month, day);
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                // Falls through to the failure return below — an out-of-range day/month/year
                // combination (e.g. day 32, or a wrongly-guessed order giving month 25) isn't
                // a real date, just a candidate that didn't pan out.
            }
        }

        date = default;
        return false;
    }
}

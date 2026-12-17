// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Globalization;
using System.Text.RegularExpressions;

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.5's amount half — pure parsing, no I/O: given a <see cref="Cell"/> (or plain
/// text) and a decimal separator already decided for its column, turn it into a
/// <see cref="decimal"/>.
/// </summary>
public static class AmountParsing
{
    // Keeps digits, both possible separators, sign characters and accounting parentheses —
    // strips everything else (currency symbols/letters like "€", "EUR", "$"...). Whitespace
    // survives too, only to be trimmed afterward; NumberStyles below doesn't need it kept.
    private static readonly Regex NonAmountCharacters = new(@"[^0-9,.()+\-\s]", RegexOptions.Compiled);

    private const NumberStyles AmountStyle =
        NumberStyles.AllowLeadingSign | NumberStyles.AllowTrailingSign | NumberStyles.AllowParentheses
        | NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;

    /// <summary>
    /// Spec 9.5: "celdas numéricas de Excel: se convierten a decimal y se redondean a 2
    /// decimales" — no text parsing involved at all when the cell is already a number.
    /// Otherwise, the cell's text is parsed with <paramref name="decimalSeparator"/>.
    /// </summary>
    public static decimal? TryParseAmount(Cell cell, char decimalSeparator)
    {
        if (cell.Number is { } number)
        {
            return Math.Round((decimal)number, 2, MidpointRounding.AwayFromZero);
        }

        return cell.Text.Length == 0 ? null : TryParseAmountText(cell.Text, decimalSeparator);
    }

    /// <summary>
    /// Handles every shape spec 9.5 lists as an example: "1.234,56", "-58,40", "58,40-"
    /// (trailing sign), "1,234.56", "58.40 €", "EUR 58,40", "(58,40)" (accounting negative).
    /// </summary>
    public static decimal? TryParseAmountText(string text, char decimalSeparator)
    {
        var thousandsSeparator = decimalSeparator == ',' ? '.' : ',';
        var cleaned = NonAmountCharacters.Replace(text, string.Empty).Trim();

        if (cleaned.Length == 0)
        {
            return null;
        }

        var format = new NumberFormatInfo
        {
            NumberDecimalSeparator = decimalSeparator.ToString(),
            NumberGroupSeparator = thousandsSeparator.ToString(),
        };

        return decimal.TryParse(cleaned, AmountStyle, format, out var value) ? value : null;
    }

    /// <summary>
    /// Spec 9.5's three rules, in order, scanning every value in a column once:
    /// <list type="number">
    /// <item>a value with both `.` and `,` — whichever appears <em>last</em> is the decimal one;</item>
    /// <item>a value with only `,`, followed by exactly 1-2 trailing digits — `,` is decimal;</item>
    /// <item>a value with only `.`, followed by exactly 3 digits, counts as thousands-grouping
    /// evidence instead of decimal evidence — but only once something else in the column has
    /// already shown `,` to be the real decimal separator (rule 2, or rule 1 picking `,`).</item>
    /// </list>
    /// Whichever separator ends up with more supporting values wins; with no evidence at all,
    /// defaults to `,` (not explicitly in the spec, but consistent with the rest of the app
    /// treating Spanish formatting as the default).
    /// </summary>
    public static char DetermineDecimalSeparator(IEnumerable<string> columnTexts)
    {
        var texts = columnTexts as IReadOnlyList<string> ?? columnTexts.ToList();
        int commaVotes = 0, dotVotes = 0;

        foreach (var text in texts)
        {
            var lastComma = text.LastIndexOf(',');
            var lastDot = text.LastIndexOf('.');

            if (lastComma >= 0 && lastDot >= 0)
            {
                if (lastComma > lastDot)
                {
                    commaVotes++;
                }
                else
                {
                    dotVotes++;
                }
            }
            else if (lastComma >= 0 && DigitsImmediatelyAfter(text, lastComma) is 1 or 2)
            {
                commaVotes++;
            }
            else if (lastDot >= 0 && DigitsImmediatelyAfter(text, lastDot) is 1 or 2)
            {
                dotVotes++;
            }

            // A dot followed by exactly 3 digits and nothing else in the value (thousands
            // shape, e.g. "1.234") never votes for dot-as-decimal — it's handled by simply
            // not casting a vote above, so it can't outweigh real decimal evidence elsewhere.
        }

        if (commaVotes == 0 && dotVotes == 0)
        {
            return ',';
        }

        return commaVotes >= dotVotes ? ',' : '.';
    }

    private static int DigitsImmediatelyAfter(string text, int separatorIndex)
    {
        var count = 0;

        for (var i = separatorIndex + 1; i < text.Length && char.IsDigit(text[i]); i++)
        {
            count++;
        }

        return count;
    }
}

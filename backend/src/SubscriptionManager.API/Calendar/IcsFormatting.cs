// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text;

namespace SubscriptionManager.API.Calendar;

/// <summary>
/// Spec 11.3 (Fase 5, mini-fase A) — the two RFC 5545 formatting rules every ICS content line
/// needs: escaping the characters that are otherwise significant to the format, and folding a
/// line once it grows past 75 octets. Pure text manipulation — no calendar/event knowledge at
/// all; <see cref="FoldLine"/> doesn't add the final CRLF terminator either, since that's a
/// property of how whole content lines get joined into a document, not of one line's own shape.
/// </summary>
public static class IcsFormatting
{
    private const int MaxOctetsPerLine = 75;

    /// <summary>
    /// Escapes <c>\</c>, <c>;</c>, <c>,</c> and line breaks for use inside an ICS text value
    /// (SUMMARY, DESCRIPTION...) — "se escapan \, ;, , y los saltos de linea" (spec 11.3).
    /// <c>\</c> is escaped first, before the other three: escaping <c>;</c>/<c>,</c>/newlines
    /// first would introduce new backslashes that a later backslash-pass would double-escape.
    /// </summary>
    public static string Escape(string text) => text
        .Replace("\\", "\\\\")
        .Replace(";", "\\;")
        .Replace(",", "\\,")
        .Replace("\r\n", "\\n")
        .Replace("\n", "\\n");

    /// <summary>
    /// Folds one already-complete content line ("SUMMARY:..." and so on) to 75 octets per
    /// physical line, continuation lines starting with a single space — "lineas... plegadas a
    /// 75 octetos sin partir caracteres UTF-8" (spec 11.3). Measured in UTF-8 bytes, not .NET
    /// chars: a line full of "é"/"€" hits the limit sooner than its <c>string.Length</c> would
    /// suggest. Returns the line unchanged (no continuation at all) when it already fits.
    /// </summary>
    public static string FoldLine(string line)
    {
        var bytes = Encoding.UTF8.GetBytes(line);

        if (bytes.Length <= MaxOctetsPerLine)
        {
            return line;
        }

        var segments = new List<string>();
        var position = 0;

        while (position < bytes.Length)
        {
            // Every continuation line opens with the one space that marks it as a
            // continuation (RFC 5545) — that space itself counts toward its 75 octets.
            var budget = segments.Count == 0 ? MaxOctetsPerLine : MaxOctetsPerLine - 1;
            var length = Math.Min(budget, bytes.Length - position);

            // Back off while the next byte is a UTF-8 continuation byte (10xxxxxx) — never
            // cut a multi-byte character in half.
            while (length > 0 && position + length < bytes.Length && (bytes[position + length] & 0b1100_0000) == 0b1000_0000)
            {
                length--;
            }

            segments.Add(Encoding.UTF8.GetString(bytes, position, length));
            position += length;
        }

        return string.Join("\r\n ", segments);
    }
}

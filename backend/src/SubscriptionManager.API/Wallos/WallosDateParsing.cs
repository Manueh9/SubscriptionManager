// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Globalization;

namespace SubscriptionManager.API.Wallos;

/// <summary>
/// Spec 11.2's "Fecha de referencia" (<c>Next Payment</c>/<c>next_payment</c>) — Fase 6
/// mini-fase C. Unlike the bank importer (spec 9.5), there's no column of several dates to
/// vote day/month order from here, just one value per subscription — so this tries ISO
/// (<c>yyyy-MM-dd</c>, format B's likely raw-database shape) first, then the Spanish
/// day-first default the rest of the app assumes, then month-first as a last resort for a
/// US-formatted export. Pending real-file verification (see Wallos.es.md) may reorder these.
/// </summary>
public static class WallosDateParsing
{
    private static readonly string[] Formats = ["yyyy-MM-dd", "yyyy/MM/dd", "dd/MM/yyyy", "dd-MM-yyyy", "MM/dd/yyyy"];

    public static DateOnly? TryParseDate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var trimmed = text.Trim();

        foreach (var format in Formats)
        {
            if (DateOnly.TryParseExact(trimmed, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return date;
            }
        }

        return null;
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.4's sign-column token pairs ("D/H, Debe/Haber, Cargo/Abono o -/+"), shared by
/// <see cref="ColumnDetection"/> (which column, if any, is the sign column) and
/// <see cref="MovementNormalization"/> (which sign a given cell in that column means).
/// </summary>
internal static class SignTokens
{
    private static readonly (string Negative, string Positive)[] Pairs =
    [
        ("d", "h"),
        ("debe", "haber"),
        ("cargo", "abono"),
        ("-", "+"),
    ];

    /// <summary>True if the column's distinct normalized values are exactly one of the known pairs — nothing more, nothing less.</summary>
    public static bool IsKnownPair(IReadOnlySet<string> normalizedDistinctValues) =>
        Pairs.Any(pair => normalizedDistinctValues.SetEquals(new[] { pair.Negative, pair.Positive }));

    /// <summary>-1 for a "cargo" side token ("D", "Debe", "Cargo", "-"), +1 for an "abono" side token, or null if the text matches no known token.</summary>
    public static int? SignOf(string text)
    {
        var normalized = TextNormalization.Normalize(text);

        foreach (var pair in Pairs)
        {
            if (normalized == pair.Negative)
            {
                return -1;
            }

            if (normalized == pair.Positive)
            {
                return 1;
            }
        }

        return null;
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.RegularExpressions;

namespace SubscriptionManager.API.Import;

/// <summary>One concept, normalized identically across every movement that shares it, with every charge (spec 9.6: "cargos, importe &lt; 0") filed under it.</summary>
public sealed record ConceptGroup(string NormalizedConcept, IReadOnlyList<Movement> Charges);

/// <summary>
/// Spec 9.6, steps 1 and the first half of 2 — mini-fase E1: normalizing a bank concept down
/// to the text that identifies the *service*, stripped of anything that varies movement to
/// movement (references, card masks, dates, a handful of boilerplate prefixes), and grouping
/// charges that end up with the same normalized concept.
/// </summary>
public static class ConceptGrouping
{
    private static readonly Regex CardMaskOrLongDigits = new(@"X{4,}\d*|\d{4,}", RegexOptions.Compiled);
    private static readonly Regex ShortDate = new(@"\b\d{1,2}/\d{1,2}\b", RegexOptions.Compiled);

    // A run of "/", "-" or "." left dangling by the removals above — either at an edge, or
    // isolated between two spaces (e.g. "01/02/2026" loses "01/02" to ShortDate and "2026" to
    // CardMaskOrLongDigits, leaving a lone "/" neither rule was asked to clean up by itself).
    private static readonly Regex DanglingPunctuation = new(@"(^|(?<=\s))[/\-.]+((?=\s)|$)", RegexOptions.Compiled);

    // Longest first, so "ADEUDO SEPA" is tried before "ADEUDO" — checking the shorter one
    // first would strip only "ADEUDO" and leave a dangling "SEPA" behind.
    private static readonly string[] Prefixes =
    [
        "RECIBO", "ADEUDO", "ADEUDO SEPA", "CARGO", "DOMICILIACION",
        "COMPRA TARJ.", "COMPRA TARJETA", "PAGO", "TRANSFERENCIA A", "TRANSF.",
    ];

    private static readonly string[] PrefixesByDescendingLength = [.. Prefixes.OrderByDescending(prefix => prefix.Length)];

    /// <summary>Spec 9.6 step 1, applied in full: uppercase and accent-free, references/masks/dates gone, one boilerplate prefix stripped, whitespace collapsed to single spaces.</summary>
    public static string Normalize(string concept)
    {
        var upper = TextNormalization.StripAccents(concept).ToUpperInvariant();
        var withoutDates = ShortDate.Replace(upper, string.Empty);
        var withoutReferences = CardMaskOrLongDigits.Replace(withoutDates, string.Empty);
        var withoutPrefix = RemoveLeadingPrefix(TextNormalization.CollapseWhitespace(withoutReferences));

        return TextNormalization.CollapseWhitespace(DanglingPunctuation.Replace(withoutPrefix, string.Empty));
    }

    /// <summary>Spec 9.6 step 2's "agrupa por concepto normalizado identico" — over the charges only, taken in absolute value as the spec says, though the sign stays on <see cref="Movement.Amount"/> itself; callers that need the magnitude take it from there.</summary>
    public static IReadOnlyList<ConceptGroup> Group(IEnumerable<Movement> movements) =>
        movements
            .Where(movement => movement.Amount < 0)
            .GroupBy(movement => Normalize(movement.Concept))
            .Select(group => new ConceptGroup(group.Key, group.ToList()))
            .ToList();

    private static string RemoveLeadingPrefix(string text)
    {
        foreach (var prefix in PrefixesByDescendingLength)
        {
            if (text.StartsWith(prefix, StringComparison.Ordinal))
            {
                return text[prefix.Length..];
            }
        }

        return text;
    }
}

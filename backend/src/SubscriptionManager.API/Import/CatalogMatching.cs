// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;

namespace SubscriptionManager.API.Import;

/// <summary>Exactly one of <see cref="Item"/>/<see cref="KindHint"/> is set — never both, never neither. <see cref="Pattern"/> is whichever bank pattern actually won.</summary>
public sealed record CatalogMatch(CatalogItem? Item, CatalogKindHint? KindHint, string Pattern);

/// <summary>
/// Spec 9.6's catalog step — mini-fase E4, first half: matching a normalized concept against
/// the embedded catalog's <c>bankPatterns</c> (items first, <c>kindHints</c> only as a
/// fallback), and the luz/gas special case. Pure — takes the <see cref="CatalogDocument"/> as
/// plain data, same as every other file in <c>Import/</c>.
/// </summary>
public static class CatalogMatching
{
    private const string LuzId = "luz";
    private const string GasId = "gas";

    /// <summary>"Si el concepto contiene un bankPattern, la serie es ese elemento... Si no coincide con ningun elemento, se prueban los kindHints." Items are tried first and win outright — a pattern shared between an item and a kindHint always resolves to the item (spec 10.2's note), never to whichever pattern string happens to be longer.</summary>
    public static CatalogMatch? Match(string normalizedConcept, CatalogDocument catalog)
    {
        var itemMatch = FindLongestMatch(normalizedConcept, catalog.Items, item => item.BankPatterns);
        if (itemMatch is not null)
        {
            return new CatalogMatch(itemMatch.Value.Candidate, null, itemMatch.Value.Pattern);
        }

        var hintMatch = FindLongestMatch(normalizedConcept, catalog.KindHints, hint => hint.BankPatterns);
        return hintMatch is not null ? new CatalogMatch(null, hintMatch.Value.Candidate, hintMatch.Value.Pattern) : null;
    }

    /// <summary>
    /// Spec 9.6: several companies sell both, under the same bank concept. Only applies when
    /// <paramref name="match"/> landed on the "luz" or "gas" item specifically; for anything
    /// else it just hands back <see cref="CatalogMatch.Item"/> untouched.
    /// </summary>
    public static CatalogItem? DisambiguateLuzOrGas(CatalogMatch match, string normalizedConcept, CatalogDocument catalog)
    {
        if (match.Item is not { } item || item.Id is not (LuzId or GasId))
        {
            return match.Item;
        }

        var leftover = normalizedConcept.Replace(match.Pattern, string.Empty, StringComparison.Ordinal);

        if (leftover.Contains("LUZ", StringComparison.Ordinal) || leftover.Contains("ELECTRICIDAD", StringComparison.Ordinal) || leftover.Contains("ELECTRICA", StringComparison.Ordinal))
        {
            return catalog.Items.FirstOrDefault(candidate => candidate.Id == LuzId) ?? item;
        }

        if (leftover.Contains("GAS", StringComparison.Ordinal))
        {
            return catalog.Items.FirstOrDefault(candidate => candidate.Id == GasId) ?? item;
        }

        // "Si no hay pista, se queda el elemento del patron y el usuario lo corrige en la revision."
        return item;
    }

    /// <summary>
    /// Spec 9.6 step 3's catalog-dependent <c>High</c> bump, applied here (not in
    /// <c>SeriesClassifier</c>, which has no catalog access): "tambien coincidencia con
    /// catalogo, 2 o mas cargos y regular" reaches <c>High</c> even when the content-only
    /// classification (mini-fase E3) only got as far as <c>Medium</c> or the bucket — as long
    /// as the series is regular; an irregular one never gets promoted just for matching. This
    /// only ever upgrades, never downgrades, whatever <see cref="SeriesClassifier"/> decided.
    /// The other catalog bump (a single charge matching the catalog reaching <c>Medium</c>) is
    /// spec 9.6 step 4's special case, applied in mini-fase E5 — a lone charge never goes
    /// through <see cref="SeriesClassifier"/> at all, so there is no base confidence here to bump.
    /// </summary>
    public static RecurrenceConfidence ApplyCatalogConfidenceBump(RecurrenceConfidence baseConfidence, int chargeCount, bool isRegular, CatalogMatch? match)
    {
        if (match is not null && chargeCount >= 2 && isRegular)
        {
            return RecurrenceConfidence.High;
        }

        return baseConfidence;
    }

    private static (T Candidate, string Pattern)? FindLongestMatch<T>(
        string concept, IReadOnlyList<T> candidates, Func<T, IReadOnlyList<string>> patternsOf)
    {
        (T Candidate, string Pattern)? best = null;

        foreach (var candidate in candidates)
        {
            foreach (var pattern in patternsOf(candidate))
            {
                if (MatchesPattern(concept, pattern) && (best is null || pattern.Length > best.Value.Pattern.Length))
                {
                    best = (candidate, pattern);
                }
            }
        }

        return best;
    }

    /// <summary>
    /// A pattern ending in "*" matches the start of the concept literally — Google's own
    /// billing descriptors contain a real asterisk ("GOOGLE *YOUTUBE MUSIC"), so no wildcard
    /// expansion is needed, just a prefix check including the asterisk itself. Every other
    /// pattern must match as a whole word, not as part of a longer one — spec 10.3's point
    /// about short/ambiguous patterns ("D", "O2", "HBO", "IBI"...), applied uniformly rather
    /// than kept as a separate list to maintain, since it never changes an unambiguous pattern's result.
    /// </summary>
    private static bool MatchesPattern(string concept, string pattern) =>
        pattern.EndsWith('*') ? concept.StartsWith(pattern, StringComparison.Ordinal) : ContainsAsWord(concept, pattern);

    /// <summary>
    /// A hand-rolled word-boundary check instead of regex <c>\b</c>: several real patterns end
    /// in punctuation ("C.P."), and <c>\b</c> only fires at a word/non-word transition — two
    /// non-word characters in a row (the pattern's trailing "." followed by a space) never
    /// produces one, so a regex boundary would wrongly reject "C.P. COMUNIDAD". Checking
    /// letter-or-digit directly on both sides instead works regardless of what the pattern itself ends with.
    /// </summary>
    private static bool ContainsAsWord(string concept, string pattern)
    {
        var searchFrom = 0;

        while (true)
        {
            var index = concept.IndexOf(pattern, searchFrom, StringComparison.Ordinal);
            if (index < 0)
            {
                return false;
            }

            var before = index == 0 || !char.IsLetterOrDigit(concept[index - 1]);
            var afterIndex = index + pattern.Length;
            var after = afterIndex == concept.Length || !char.IsLetterOrDigit(concept[afterIndex]);

            if (before && after)
            {
                return true;
            }

            searchFrom = index + 1;
        }
    }
}

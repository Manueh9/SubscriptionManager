// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;

namespace SubscriptionManager.API.Import;

/// <summary>Spec 7.4's <c>GET .../detections</c>: the charges worth proposing as fixed expenses, the ones probably not worth it, and the annual catalog items a short statement never had the chance to show.</summary>
public sealed record SessionDetectionResult(
    IReadOnlyList<RecurringChargeDetection> Detections,
    IReadOnlyList<RecurringChargeDetection> Discarded,
    AnnualSuggestionsResult AnnualSuggestions);

/// <summary>
/// Mini-fase G4's composition root: runs the whole of spec 9.6 (mini-fases E1-E5) and 9.7
/// (mini-fase F) over every movement in an import session. Everything here is already built
/// and tested in isolation — this just wires the pieces together in the order 9.6 describes
/// them, over the session as a whole rather than one file at a time.
/// </summary>
public static class SessionDetection
{
    // "Ordenados por numero de cargos, maximo 10" (spec 9.6 step 3's bucket).
    private const int MaxDiscardedCount = 10;

    public static SessionDetectionResult Detect(IReadOnlyList<Movement> sessionMovements, CatalogDocument catalog)
    {
        var deduplicated = MovementNormalization.Deduplicate(sessionMovements);
        var groups = ConceptGrouping.Group(deduplicated);

        var seriesWithMatch = groups
            .SelectMany(group => SeriesSplitting.Split(group).Select(series => (Series: series, Match: ResolveCatalogMatch(group.NormalizedConcept, catalog))))
            .ToList();

        // SeriesMerging only ever merges on a concrete CatalogItem (never a bare kindHint, see
        // its own docs) — so only that subset needs to go through it at all; a kindHint or
        // no-match entry passes straight to Assemble with its original Match untouched.
        var mergeCandidates = seriesWithMatch.Where(entry => entry.Match?.Item is not null).Select(entry => (entry.Series, Item: entry.Match!.Item)).ToList();
        var passThrough = seriesWithMatch.Where(entry => entry.Match?.Item is null).ToList();

        var mergedWithItem = SeriesMerging.MergeByCatalog(mergeCandidates);

        var detections = new List<RecurringChargeDetection>();
        var discarded = new List<RecurringChargeDetection>();

        void Collect(ChargeSeries series, CatalogMatch? match)
        {
            var detection = DetectionAssembly.Assemble(series, match, Guid.NewGuid().ToString("n"));
            if (detection is null)
            {
                return; // a lone charge with no annual catalog match — not enough evidence either way
            }

            (detection.Confidence == RecurrenceConfidence.NotLikelyFixed ? discarded : detections).Add(detection);
        }

        foreach (var (series, item) in mergedWithItem)
        {
            Collect(series, item is null ? null : new CatalogMatch(item, null, string.Empty));
        }

        foreach (var entry in passThrough)
        {
            Collect(entry.Series, entry.Match);
        }

        var detectedCatalogIds = detections.Where(detection => detection.CatalogId is not null).Select(detection => detection.CatalogId!).ToHashSet();
        var annualSuggestions = AnnualSuggestions.Suggest(sessionMovements, detectedCatalogIds, catalog);

        var topDiscarded = discarded.OrderByDescending(detection => detection.Movements.Count).Take(MaxDiscardedCount).ToList();

        return new SessionDetectionResult(detections, topDiscarded, annualSuggestions);
    }

    /// <summary>The catalog match for one concept, with luz/gas already resolved to its final item — so every later step can just read <see cref="CatalogMatch.Item"/> without redoing that disambiguation.</summary>
    private static CatalogMatch? ResolveCatalogMatch(string normalizedConcept, CatalogDocument catalog)
    {
        var match = CatalogMatching.Match(normalizedConcept, catalog);
        if (match?.Item is null)
        {
            return match;
        }

        var resolvedItem = CatalogMatching.DisambiguateLuzOrGas(match, normalizedConcept, catalog);
        return match with { Item = resolvedItem };
    }
}

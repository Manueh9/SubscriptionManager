// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.6's catalog step, second half — mini-fase E4: "une grupos distintos solo si
/// coinciden con el mismo elemento del catalogo y juntos forman una unica serie regular" —
/// the case of a bank renaming a concept mid-period, so the same real charge ends up split
/// across two differently-worded <see cref="ConceptGroup"/>s (and so two separate series).
/// </summary>
public static class SeriesMerging
{
    /// <summary>
    /// Only entries with a concrete <see cref="CatalogItem"/> are ever merge candidates — a
    /// bare <see cref="CatalogKindHint"/> match only pins down a <c>Kind</c>, not a specific
    /// service, so grouping by it would merge genuinely different services (e.g. two different
    /// insurance policies that both only matched a generic "insurance" hint). The catalog item
    /// (or lack of one) travels along with every series in the result, merged or not — mini-
    /// fase G4 still needs it to assemble each series' final <see cref="RecurringChargeDetection"/>.
    /// </summary>
    public static IReadOnlyList<(ChargeSeries Series, CatalogItem? Item)> MergeByCatalog(IReadOnlyList<(ChargeSeries Series, CatalogItem? Item)> seriesWithCatalog)
    {
        var merged = new List<(ChargeSeries Series, CatalogItem? Item)>();
        var consumedIndexes = new HashSet<int>();

        var groupsById = seriesWithCatalog
            .Select((entry, index) => (entry.Series, entry.Item, Index: index))
            .Where(entry => entry.Item is not null)
            .GroupBy(entry => entry.Item!.Id);

        foreach (var group in groupsById)
        {
            var entries = group.ToList();
            if (entries.Count < 2)
            {
                continue;
            }

            var combined = entries.SelectMany(entry => entry.Series.Charges).OrderBy(charge => charge.Date).ToList();

            // "Forman una unica serie regular" isn't just checked with SeriesClassifier's
            // regularity — two genuinely different series that merely land in nearby periods
            // (two Apple subscriptions on day 5 and day 20, say) can look "regular" once
            // combined, as a faster interval that neither series actually has on its own.
            // Feeding the combined charges back through SeriesSplitting (mini-fase E2) is a
            // stronger test: a real rename-mid-period re-combines into one series (same day,
            // same/compatible amount, no real collision to split on), while two truly separate
            // series fall right back apart into the same split SeriesSplitting would have
            // produced from the start.
            var reSplit = SeriesSplitting.Split(new ConceptGroup(entries[0].Item!.Id, combined));

            if (reSplit.Count != 1)
            {
                continue;
            }

            merged.Add((reSplit[0], entries[0].Item));
            foreach (var entry in entries)
            {
                consumedIndexes.Add(entry.Index);
            }
        }

        for (var index = 0; index < seriesWithCatalog.Count; index++)
        {
            if (!consumedIndexes.Contains(index))
            {
                merged.Add(seriesWithCatalog[index]);
            }
        }

        return merged;
    }
}

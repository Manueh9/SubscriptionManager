// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.7's result: the catalog items worth suggesting, plus the covered period itself —
/// the caller (mini-fase G) needs <see cref="CoveredMonths"/> to build the exact explanatory
/// text ("con seis meses de movimientos no se ven los cobros de una vez al ano").
/// </summary>
public sealed record AnnualSuggestionsResult(IReadOnlyList<CatalogItem> Items, int CoveredMonths);

/// <summary>
/// Spec 9.7 — mini-fase F: if the session's movements don't cover a full year, some annual
/// catalog items (insurance, Amazon Prime, IBI...) could easily be missing from the detected
/// charges simply because they never had a chance to appear, not because they don't exist.
/// </summary>
public static class AnnualSuggestions
{
    // "Si el periodo cubierto por la sesion es menor de 13 meses" — 13, not 12, so a session
    // covering exactly one full year (12 calendar months) still gets suggestions; only
    // strictly more than a year's worth of data rules them out.
    private const int MinimumMonthsToAssumeFullYearCoverage = 13;

    public static AnnualSuggestionsResult Suggest(IReadOnlyList<Movement> sessionMovements, IReadOnlySet<string> detectedCatalogIds, CatalogDocument catalog)
    {
        if (sessionMovements.Count == 0)
        {
            return new AnnualSuggestionsResult([], 0);
        }

        var coveredMonths = MonthsBetween(sessionMovements.Min(movement => movement.Date), sessionMovements.Max(movement => movement.Date));

        if (coveredMonths >= MinimumMonthsToAssumeFullYearCoverage)
        {
            return new AnnualSuggestionsResult([], coveredMonths);
        }

        var missing = catalog.Items.Where(item => item.SuggestIfMissing && !detectedCatalogIds.Contains(item.Id)).ToList();

        return new AnnualSuggestionsResult(missing, coveredMonths);
    }

    /// <summary>Calendar months spanned, inclusive of both ends — January through June is 6, not 5.</summary>
    private static int MonthsBetween(DateOnly start, DateOnly end) => ((end.Year - start.Year) * 12) + (end.Month - start.Month) + 1;
}

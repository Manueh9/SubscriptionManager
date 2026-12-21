// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>One recurring charge, as a run of movements that <see cref="SeriesSplitting"/> decided belong together.</summary>
public sealed record ChargeSeries(IReadOnlyList<Movement> Charges);

/// <summary>
/// Spec 9.6, step 2's second half — mini-fase E2: a <see cref="ConceptGroup"/> can hold more
/// than one real recurring charge (the luz and gas of the same company under the same bank
/// concept; two mobile lines; several Apple subscriptions) — this splits it back into one
/// <see cref="ChargeSeries"/> per actual charge.
/// </summary>
public static class SeriesSplitting
{
    private const int DayOfMonthMargin = 3;
    private const decimal FixedAmountTolerance = 0.01m; // 1%

    // At or above this many charges in a typical month, the cadence is weekly-ish — "day of
    // month" is meaningless there (a weekly charge naturally lands on 4-5 different days across
    // a month, which isn't a collision between two different series, just one series moving
    // through the month). Spec 9.6's own examples for this split ("dos cargos en el mismo mes",
    // two mobile lines, several Apple subscriptions) are all monthly-or-slower, so day-of-month
    // clustering is only attempted below this density. The overall gap between charges can't be
    // used for this instead: two interleaved ~30-day services 15 days apart from each other look
    // just as "frequent" by that measure as one real weekly or biweekly service — only counting
    // charges per calendar month tells them apart (2/month for the former, 4-5/month for the
    // latter). A genuine biweekly single service (~2/month) is the one real case this can't
    // distinguish from two interleaved monthly ones — an accepted limitation.
    private const int FrequentChargesPerMonthThreshold = 4;

    public static IReadOnlyList<ChargeSeries> Split(ConceptGroup group)
    {
        var charges = group.Charges.OrderBy(charge => charge.Date).ToList();

        if (charges.Count <= 1 || !NeedsSplitting(charges))
        {
            return [new ChargeSeries(charges)];
        }

        var series = new List<List<Movement>>();

        foreach (var charge in charges)
        {
            var dayMatches = series.Where(candidate => IsDayOfMonthMatch(candidate, charge)).ToList();
            var eligible = dayMatches.Where(candidate => PassesAmountGate(candidate, charge)).ToList();

            if (eligible.Count == 0)
            {
                series.Add([charge]);
                continue;
            }

            eligible.OrderBy(candidate => Math.Abs(Mean(candidate) - Math.Abs(charge.Amount))).First().Add(charge);
        }

        return series.Select(seriesCharges => new ChargeSeries(seriesCharges)).ToList();
    }

    /// <summary>"Si un grupo tiene mas de un cargo dentro del mismo periodo [mes]" — but only once the cadence itself is monthly-or-slower; see <see cref="FrequentChargesPerMonthThreshold"/>.</summary>
    private static bool NeedsSplitting(IReadOnlyList<Movement> charges)
    {
        var chargesPerMonth = charges.GroupBy(charge => (charge.Date.Year, charge.Date.Month)).Select(month => month.Count()).ToList();

        if (Median(chargesPerMonth.Select(count => (double)count).ToList()) >= FrequentChargesPerMonthThreshold)
        {
            return false;
        }

        return chargesPerMonth.Any(count => count > 1);
    }

    private static bool IsDayOfMonthMatch(List<Movement> series, Movement charge) =>
        Math.Abs(RepresentativeDay(series) - charge.Date.Day) <= DayOfMonthMargin;

    private static double RepresentativeDay(List<Movement> series) => series.Average(charge => charge.Date.Day);

    /// <summary>
    /// "En los fijos, +-1%; en los variables, cada cargo va a la serie cuya media este mas
    /// cerca." A series isn't called fixed until it has at least 2 charges that already agree
    /// within 1% — with only 1 charge (or already-diverging ones), there's no hard amount
    /// requirement yet, only the day-of-month match from <see cref="IsDayOfMonthMatch"/>; the
    /// closest-mean comparison in <see cref="Split"/> is what actually picks among candidates.
    /// </summary>
    private static bool PassesAmountGate(List<Movement> series, Movement charge)
    {
        if (series.Count < 2)
        {
            return true;
        }

        var mean = Mean(series);
        var isFixedSoFar = series.All(c => Math.Abs(Math.Abs(c.Amount) - mean) <= mean * FixedAmountTolerance);

        return !isFixedSoFar || Math.Abs(Math.Abs(charge.Amount) - mean) <= mean * FixedAmountTolerance;
    }

    private static decimal Mean(List<Movement> series) => series.Average(charge => Math.Abs(charge.Amount));

    private static double Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return 0;
        }

        var sorted = values.OrderBy(value => value).ToList();
        var middle = sorted.Count / 2;

        return sorted.Count % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2.0 : sorted[middle];
    }
}

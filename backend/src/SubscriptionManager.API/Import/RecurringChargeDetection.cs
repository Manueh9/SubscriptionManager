// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.6 step 5's final proposal shape. <see cref="DetectionId"/> is assigned by the
/// caller (mini-fase G's import session), not generated here — this module stays a pure
/// function of its inputs, same as the rest of <c>Import/</c>.
/// </summary>
public sealed record RecurringChargeDetection(
    string DetectionId,
    string Name,
    ExpenseKind Kind,
    string AccentColor,
    string Icon,
    int IntervalCount,
    IntervalUnit IntervalUnit,
    AmountMode AmountMode,
    decimal Amount,
    DateOnly AnchorDate,
    int? ActiveMonthsSuggestion,
    RecurrenceConfidence Confidence,
    string BankConcept,
    IReadOnlyList<Movement> Movements,
    string? CatalogId);

/// <summary>
/// Spec 9.6 steps 4 and 5 — mini-fase E5, the last sub-step: the two catalog-dependent
/// special cases (a lone annual catalog charge; two catalog-matched charges with no fitting
/// interval) and assembling every other series into its final <see cref="RecurringChargeDetection"/>.
/// Transfers (9.6's third special case) need no code at all — <see cref="ConceptGrouping"/>
/// already strips "TRANSFERENCIA A"/"TRANSF." as ordinary prefixes, so a transfer's concept
/// normalizes and groups exactly like any other charge's, with no special-casing anywhere in
/// the pipeline to exclude it.
/// </summary>
public static class DetectionAssembly
{
    // Spec 4.9's defaults for ExpenseKind.Other — used only when there's no catalog item at
    // all to take kind/color/icon from (a bare kindHint still leaves kind unknown enough that
    // 9.6 says to fall back to Other's defaults, not to whatever the hint's Kind says).
    private const string OtherDefaultAccentColor = "#8F99AA";
    private const string OtherDefaultIcon = "receipt";

    /// <summary>Null only for spec 9.6 step 4's first special case not applying: a lone charge whose catalog item (if any) isn't an annual one never becomes a proposal at all.</summary>
    public static RecurringChargeDetection? Assemble(ChargeSeries series, CatalogMatch? catalogMatch, CatalogItem? resolvedItem, string detectionId)
    {
        var charges = series.Charges.OrderBy(charge => charge.Date).ToList();

        if (charges.Count == 1)
        {
            if (resolvedItem is not { IntervalUnit: IntervalUnit.Year })
            {
                return null;
            }

            var (soloMode, soloAmount) = DetermineDisplayAmount(charges, amountClassification: null);
            return BuildDetection(charges, resolvedItem, resolvedItem.IntervalCount, resolvedItem.IntervalUnit, soloMode, soloAmount, RecurrenceConfidence.Medium, detectionId);
        }

        var classification = SeriesClassifier.Classify(series);

        // Spec 9.6 step 4's second special case: a catalog match rescues 2 charges that
        // content alone couldn't assign any named interval to (the IBI-split-into-two-
        // instalments example) — the catalog's own interval and months stand in, confidence
        // is always Medium, and this never falls through to the generic catalog confidence
        // bump below (which would otherwise have nothing to check an interval against anyway).
        if (charges.Count == 2 && classification.Interval is null && resolvedItem is not null)
        {
            var (pairMode, pairAmount) = DetermineDisplayAmount(charges, classification.Amount);
            return BuildDetection(charges, resolvedItem, resolvedItem.IntervalCount, resolvedItem.IntervalUnit, pairMode, pairAmount, RecurrenceConfidence.Medium, detectionId);
        }

        var confidence = CatalogMatching.ApplyCatalogConfidenceBump(classification.Confidence, charges.Count, classification.IsRegular, catalogMatch);

        // No named bucket fit — still report *something* descriptive (spec never says what
        // the bucket's own entries should show for intervalCount/intervalUnit), rather than
        // leaving the shape half-filled.
        var interval = classification.Interval ?? new IntervalAssignment((int)Math.Round(classification.MedianGapDays), IntervalUnit.Day);

        var (mode, amount) = DetermineDisplayAmount(charges, classification.Amount);

        return BuildDetection(charges, resolvedItem, interval.Count, interval.Unit, mode, amount, confidence, detectionId);
    }

    /// <summary>"El ultimo importe si es fijo, o la media de los 3 ultimos si es variable." A single charge (no classification yet) and an irregular series both fall back to the variable-style average — there's no "fixed" value to trust in either case, only "closest we have."</summary>
    private static (AmountMode Mode, decimal Amount) DetermineDisplayAmount(IReadOnlyList<Movement> charges, AmountClassification? amountClassification)
    {
        if (amountClassification is AmountClassification.Fixed or null)
        {
            return (AmountMode.Fixed, Math.Abs(charges[^1].Amount));
        }

        var lastThree = charges.TakeLast(3).Select(charge => Math.Abs(charge.Amount)).ToList();
        return (AmountMode.Variable, Math.Round(lastThree.Average(), 2));
    }

    private static RecurringChargeDetection BuildDetection(
        IReadOnlyList<Movement> charges,
        CatalogItem? item,
        int intervalCount,
        IntervalUnit intervalUnit,
        AmountMode amountMode,
        decimal amount,
        RecurrenceConfidence confidence,
        string detectionId)
    {
        // Every charge in an un-merged series shares the same normalized concept (that's how
        // ConceptGrouping built it); a merged series (mini-fase E4) only ever happens when a
        // catalog item matched, so the fallback here never actually needs to reconcile two
        // different concepts.
        var name = item?.Name ?? ToTitleCase(ConceptGrouping.Normalize(charges[0].Concept));

        return new RecurringChargeDetection(
            detectionId,
            name,
            item?.Kind ?? ExpenseKind.Other,
            item?.AccentColor ?? OtherDefaultAccentColor,
            item?.Icon ?? OtherDefaultIcon,
            intervalCount,
            intervalUnit,
            amountMode,
            amount,
            charges[^1].Date,
            item?.ActiveMonths,
            confidence,
            MostFrequentConcept(charges),
            charges,
            item?.Id);
    }

    /// <summary>"El concepto original mas frecuente" — ties keep whichever concept appeared first, since <c>OrderByDescending</c> is a stable sort.</summary>
    private static string MostFrequentConcept(IReadOnlyList<Movement> charges) =>
        charges.GroupBy(charge => charge.Concept).OrderByDescending(group => group.Count()).First().Key;

    private static string ToTitleCase(string normalizedConcept) =>
        string.Join(' ', normalizedConcept.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant()));
}

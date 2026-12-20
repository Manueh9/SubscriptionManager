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
    // Spec 4.9's defaults by kind — used for whichever of Kind/AccentColor/Icon a concrete
    // CatalogItem doesn't supply. A CatalogKindHint carries a Kind and an Icon of its own
    // (spec 10.1: "pattern that identifies an expense's Kind") but never a color, so even a
    // hint match still needs this table for AccentColor.
    private static readonly IReadOnlyDictionary<ExpenseKind, (string AccentColor, string Icon)> DefaultsByKind = new Dictionary<ExpenseKind, (string, string)>
    {
        [ExpenseKind.Subscription] = ("#8C9BB4", "play"),
        [ExpenseKind.Utility] = ("#F5B437", "bolt"),
        [ExpenseKind.Insurance] = ("#50BEAA", "shield"),
        [ExpenseKind.Tax] = ("#B4B9C8", "landmark"),
        [ExpenseKind.Fee] = ("#E65A82", "receipt"),
        [ExpenseKind.Loan] = ("#9678DC", "bank"),
        [ExpenseKind.Other] = ("#8F99AA", "receipt"),
    };

    /// <summary>Null only for spec 9.6 step 4's first special case not applying: a lone charge whose catalog item (if any) isn't an annual one never becomes a proposal at all.</summary>
    public static RecurringChargeDetection? Assemble(ChargeSeries series, CatalogMatch? catalogMatch, string detectionId)
    {
        var item = catalogMatch?.Item;
        var hint = catalogMatch?.KindHint;
        var charges = series.Charges.OrderBy(charge => charge.Date).ToList();

        if (charges.Count == 1)
        {
            // Unlike the second special case below, a bare kindHint is enough here — most
            // annual catalog items (insurance, spec 10.2's own example) have no bankPatterns
            // of their own at all and only ever match through a kindHint; requiring a concrete
            // item would mean this case almost never fires for them in practice. The item
            // still wins when both somehow matched (it never does in this pipeline, but the
            // precedence is the same as everywhere else: the specific element over the hint).
            (int Count, IntervalUnit Unit)? annual = item is { IntervalUnit: IntervalUnit.Year }
                ? (item.IntervalCount, item.IntervalUnit)
                : hint is { IntervalUnit: IntervalUnit.Year } ? (hint.IntervalCount, hint.IntervalUnit) : null;

            if (annual is not { } annualInterval)
            {
                return null;
            }

            var (soloMode, soloAmount) = DetermineDisplayAmount(charges, amountClassification: null);
            return BuildDetection(charges, catalogMatch, annualInterval.Count, annualInterval.Unit, soloMode, soloAmount, RecurrenceConfidence.Medium, detectionId);
        }

        var classification = SeriesClassifier.Classify(series);

        // Spec 9.6 step 4's second special case: a catalog match rescues 2 charges that
        // content alone couldn't assign any named interval to (the IBI-split-into-two-
        // instalments example) — the catalog's own interval and months stand in, confidence
        // is always Medium, and this never falls through to the generic catalog confidence
        // bump below (which would otherwise have nothing to check an interval against anyway).
        // Unlike the single-charge case above, this one needs a concrete item, not just a
        // kindHint — "el intervalo y los meses por defecto del catalogo" only exist on a
        // specific element (ActiveMonths isn't even a field a kindHint has).
        if (charges.Count == 2 && classification.Interval is null && item is not null)
        {
            var (pairMode, pairAmount) = DetermineDisplayAmount(charges, classification.Amount);
            return BuildDetection(charges, catalogMatch, item.IntervalCount, item.IntervalUnit, pairMode, pairAmount, RecurrenceConfidence.Medium, detectionId);
        }

        var confidence = CatalogMatching.ApplyCatalogConfidenceBump(classification.Confidence, charges.Count, classification.IsRegular, catalogMatch);

        // No named bucket fit — still report *something* descriptive (spec never says what
        // the bucket's own entries should show for intervalCount/intervalUnit), rather than
        // leaving the shape half-filled.
        var interval = classification.Interval ?? new IntervalAssignment((int)Math.Round(classification.MedianGapDays), IntervalUnit.Day);

        var (mode, amount) = DetermineDisplayAmount(charges, classification.Amount);

        return BuildDetection(charges, catalogMatch, interval.Count, interval.Unit, mode, amount, confidence, detectionId);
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
        CatalogMatch? catalogMatch,
        int intervalCount,
        IntervalUnit intervalUnit,
        AmountMode amountMode,
        decimal amount,
        RecurrenceConfidence confidence,
        string detectionId)
    {
        var item = catalogMatch?.Item;
        var hint = catalogMatch?.KindHint;

        // "Si no coincide con ningun elemento, se prueban los kindHints... con el nombre
        // sacado del concepto" (spec 9.6) — a hint only ever pins down Kind/Icon/interval
        // defaults, never a name or a color; both still fall back exactly like "no match
        // at all" would.
        var kind = item?.Kind ?? hint?.Kind ?? ExpenseKind.Other;
        var (defaultAccentColor, defaultIcon) = DefaultsByKind[kind];

        // Every charge in an un-merged series shares the same normalized concept (that's how
        // ConceptGrouping built it); a merged series (mini-fase E4) only ever happens when a
        // catalog item matched, so the fallback here never actually needs to reconcile two
        // different concepts.
        var name = item?.Name ?? ToTitleCase(ConceptGrouping.Normalize(charges[0].Concept));

        return new RecurringChargeDetection(
            detectionId,
            name,
            kind,
            item?.AccentColor ?? defaultAccentColor,
            item?.Icon ?? hint?.Icon ?? defaultIcon,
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

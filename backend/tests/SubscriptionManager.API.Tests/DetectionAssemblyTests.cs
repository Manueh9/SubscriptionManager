// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="DetectionAssembly"/> (spec 9.6 steps 4 and 5).</summary>
public class DetectionAssemblyTests
{
    private static CatalogItem AnnualItem(string id, string name = "Seguro", int activeMonths = 0) =>
        new(id, name, [], ExpenseKind.Insurance, 1, IntervalUnit.Year, AmountMode.Fixed, activeMonths == 0 ? null : activeMonths, null, true, "#50BEAA", "shield", []);

    private static CatalogMatch ItemMatch(CatalogItem item) => new(item, null, string.Empty);

    private static Movement Charge(DateOnly date, string concept, decimal amount) => new(date, concept, -amount);

    private static ChargeSeries Series(params (DateOnly Date, string Concept, decimal Amount)[] charges) =>
        new(charges.Select(c => Charge(c.Date, c.Concept, c.Amount)).ToList());

    [Fact]
    public void Assemble_ProposesAnAnnualDetection_ForASingleCatalogAnnualCharge()
    {
        var item = AnnualItem("seguro-hogar", "Seguro de hogar", activeMonths: 0);
        var series = Series((new DateOnly(2026, 3, 10), "MAPFRE SEGUROS SA", 320.50m));

        var detection = DetectionAssembly.Assemble(series, ItemMatch(item), "det-1");

        Assert.NotNull(detection);
        Assert.Equal("Seguro de hogar", detection!.Name);
        Assert.Equal(1, detection.IntervalCount);
        Assert.Equal(IntervalUnit.Year, detection.IntervalUnit);
        Assert.Equal(AmountMode.Fixed, detection.AmountMode);
        Assert.Equal(320.50m, detection.Amount);
        Assert.Equal(new DateOnly(2026, 3, 10), detection.AnchorDate);
        Assert.Equal(RecurrenceConfidence.Medium, detection.Confidence);
        Assert.Equal("seguro-hogar", detection.CatalogId);
    }

    [Fact]
    public void Assemble_ReturnsNull_ForALoneChargeWithNoCatalogMatch()
    {
        var series = Series((new DateOnly(2026, 3, 10), "SUPERMERCADO EL ARBOL", 45.20m));

        var detection = DetectionAssembly.Assemble(series, catalogMatch: null, "det-2");

        Assert.Null(detection);
    }

    [Fact]
    public void Assemble_ReturnsNull_ForALoneChargeMatchingANonAnnualCatalogItem()
    {
        var monthlyItem = new CatalogItem("netflix", "Netflix", [], ExpenseKind.Subscription, 1, IntervalUnit.Month, AmountMode.Fixed, null, null, false, "#E12D37", "play", ["NETFLIX"]);
        var series = Series((new DateOnly(2026, 3, 10), "NETFLIX.COM", 12.99m));

        var detection = DetectionAssembly.Assemble(series, ItemMatch(monthlyItem), "det-3");

        Assert.Null(detection);
    }

    [Fact]
    public void Assemble_ProposesAGenericAnnualDetection_ForALoneChargeMatchingOnlyAnAnnualKindHint()
    {
        // Most annual catalog items (insurance, spec 10.2's own example) have no bankPatterns
        // of their own and only ever match through a kindHint — requiring a concrete item here
        // would mean this special case almost never fired for them.
        var hint = new CatalogKindHint(ExpenseKind.Insurance, 1, IntervalUnit.Year, null, "shield", ["MAPFRE"]);
        var series = Series((new DateOnly(2026, 3, 10), "MAPFRE SEGUROS SA", 320.50m));

        var detection = DetectionAssembly.Assemble(series, new CatalogMatch(null, hint, "MAPFRE"), "det-hint-1");

        Assert.NotNull(detection);
        Assert.Equal(1, detection!.IntervalCount);
        Assert.Equal(IntervalUnit.Year, detection.IntervalUnit);
        Assert.Equal(RecurrenceConfidence.Medium, detection.Confidence);
        Assert.Equal(ExpenseKind.Insurance, detection.Kind);
        Assert.Null(detection.CatalogId);
        Assert.Equal("Mapfre Seguros Sa", detection.Name);
    }

    [Fact]
    public void Assemble_ReturnsNull_ForALoneChargeMatchingANonAnnualKindHint()
    {
        var hint = new CatalogKindHint(ExpenseKind.Tax, 1, IntervalUnit.Month, null, "landmark", ["AYUNTAMIENTO"]);
        var series = Series((new DateOnly(2026, 3, 10), "AYUNTAMIENTO TASA", 45.00m));

        var detection = DetectionAssembly.Assemble(series, new CatalogMatch(null, hint, "AYUNTAMIENTO"), "det-hint-3");

        Assert.Null(detection);
    }

    [Fact]
    public void Assemble_UsesCatalogDefaults_ForTwoChargesThatMatchNoInterval()
    {
        // The IBI-split-in-two-instalments case: June and November, 5 months apart — no spec 9.6 bucket covers that gap.
        var item = new CatalogItem("ibi", "IBI", [], ExpenseKind.Tax, 1, IntervalUnit.Year, AmountMode.Fixed, null, null, true, "#B4B9C8", "landmark", ["IBI"]);
        var series = Series((new DateOnly(2026, 6, 20), "IBI AYUNTAMIENTO", 150.00m), (new DateOnly(2026, 11, 20), "IBI AYUNTAMIENTO", 150.00m));

        var detection = DetectionAssembly.Assemble(series, ItemMatch(item), "det-4");

        Assert.NotNull(detection);
        Assert.Equal(1, detection!.IntervalCount);
        Assert.Equal(IntervalUnit.Year, detection.IntervalUnit);
        Assert.Equal(RecurrenceConfidence.Medium, detection.Confidence);
        Assert.Equal(150.00m, detection.Amount);
    }

    [Fact]
    public void Assemble_ReportsTheLastAmount_ForAStrictlyFixedSeries()
    {
        var series = Series(
            (new DateOnly(2025, 11, 5), "NETFLIX.COM", 12.99m),
            (new DateOnly(2025, 12, 5), "NETFLIX.COM", 12.99m),
            (new DateOnly(2026, 1, 5), "NETFLIX.COM", 12.99m));

        var detection = DetectionAssembly.Assemble(series, catalogMatch: null, "det-6");

        Assert.Equal(AmountMode.Fixed, detection!.AmountMode);
        Assert.Equal(12.99m, detection.Amount);
    }

    [Fact]
    public void Assemble_ReportsTheAverageOfTheLastThree_ForAVariableSeries()
    {
        var series = Series(
            (new DateOnly(2025, 10, 12), "APPLE.COM/BILL", 4.99m),
            (new DateOnly(2025, 11, 12), "APPLE.COM/BILL", 14.98m),
            (new DateOnly(2025, 12, 12), "APPLE.COM/BILL", 9.99m),
            (new DateOnly(2026, 1, 12), "APPLE.COM/BILL", 12.00m));

        var detection = DetectionAssembly.Assemble(series, catalogMatch: null, "det-7");

        Assert.Equal(AmountMode.Variable, detection!.AmountMode);
        Assert.Equal(Math.Round((14.98m + 9.99m + 12.00m) / 3, 2), detection.Amount);
    }

    [Fact]
    public void Assemble_FallsBackToTheNormalizedConceptInTitleCase_WithoutACatalogMatch()
    {
        var series = Series(
            (new DateOnly(2025, 11, 5), "RECIBO IBERDROLA 111111111", 45.00m),
            (new DateOnly(2025, 12, 5), "RECIBO IBERDROLA 222222222", 48.00m),
            (new DateOnly(2026, 1, 5), "RECIBO IBERDROLA 333333333", 46.00m));

        var detection = DetectionAssembly.Assemble(series, catalogMatch: null, "det-8");

        Assert.Equal("Iberdrola", detection!.Name);
        Assert.Equal(ExpenseKind.Other, detection.Kind);
        Assert.Equal("#8F99AA", detection.AccentColor);
        Assert.Equal("receipt", detection.Icon);
        Assert.Null(detection.CatalogId);
    }

    [Fact]
    public void Assemble_UsesTheCatalogsNameKindColorAndIcon_WhenThereIsAMatch()
    {
        var item = new CatalogItem("netflix", "Netflix", [], ExpenseKind.Subscription, 1, IntervalUnit.Month, AmountMode.Fixed, null, null, false, "#E12D37", "play", ["NETFLIX"]);
        var series = Series(
            (new DateOnly(2025, 11, 5), "NETFLIX.COM", 12.99m),
            (new DateOnly(2025, 12, 5), "NETFLIX.COM", 12.99m),
            (new DateOnly(2026, 1, 5), "NETFLIX.COM", 12.99m));

        var detection = DetectionAssembly.Assemble(series, ItemMatch(item), "det-9");

        Assert.Equal("Netflix", detection!.Name);
        Assert.Equal(ExpenseKind.Subscription, detection.Kind);
        Assert.Equal("#E12D37", detection.AccentColor);
        Assert.Equal("play", detection.Icon);
        Assert.Equal("netflix", detection.CatalogId);
    }

    [Fact]
    public void Assemble_UsesTheKindHintsIconAndKind_ButAKindBasedDefaultColor_WhenOnlyAHintMatches()
    {
        // 2+ charges so the single-charge "needs a concrete item" restriction doesn't apply —
        // only the display fallback (item -> hint -> kind default) is under test here.
        var hint = new CatalogKindHint(ExpenseKind.Insurance, 1, IntervalUnit.Year, null, "shield", ["AXA"]);
        var series = Series((new DateOnly(2025, 3, 10), "AXA SEGUROS SA", 200.00m), (new DateOnly(2026, 3, 10), "AXA SEGUROS SA", 200.00m));

        var detection = DetectionAssembly.Assemble(series, new CatalogMatch(null, hint, "AXA"), "det-hint-2");

        Assert.Equal(ExpenseKind.Insurance, detection!.Kind);
        Assert.Equal("shield", detection.Icon);
        Assert.Equal("#50BEAA", detection.AccentColor); // spec 4.9's Insurance default — hints never carry their own color
        Assert.Null(detection.CatalogId);
        Assert.Equal("Axa Seguros Sa", detection.Name); // no item name available — falls back to the concept, title-cased
    }

    [Fact]
    public void Assemble_PicksTheMostFrequentOriginalConcept_AsTheBankConcept()
    {
        var series = Series(
            (new DateOnly(2025, 11, 5), "RECIBO IBERDROLA A", 45.00m),
            (new DateOnly(2025, 12, 5), "RECIBO IBERDROLA B", 48.00m),
            (new DateOnly(2026, 1, 5), "RECIBO IBERDROLA B", 46.00m));

        var detection = DetectionAssembly.Assemble(series, catalogMatch: null, "det-10");

        Assert.Equal("RECIBO IBERDROLA B", detection!.BankConcept);
    }

    [Fact]
    public void Assemble_ReportsADescriptiveDayInterval_WhenNoNamedBucketFits()
    {
        var series = Series(
            (new DateOnly(2025, 10, 1), "BAR LA ESQUINA", 8.00m),
            (new DateOnly(2025, 11, 15), "BAR LA ESQUINA", 22.00m),
            (new DateOnly(2025, 12, 30), "BAR LA ESQUINA", 5.00m));

        var detection = DetectionAssembly.Assemble(series, catalogMatch: null, "det-11");

        Assert.NotNull(detection);
        Assert.Equal(IntervalUnit.Day, detection!.IntervalUnit);
        Assert.Equal(RecurrenceConfidence.NotLikelyFixed, detection.Confidence);
    }

    [Fact]
    public void Assemble_UpgradesToHighConfidence_WhenACatalogMatchConfirmsARegularTwoChargeSeries()
    {
        var item = new CatalogItem("netflix", "Netflix", [], ExpenseKind.Subscription, 1, IntervalUnit.Month, AmountMode.Fixed, null, null, false, "#E12D37", "play", ["NETFLIX"]);
        var series = Series((new DateOnly(2025, 12, 5), "NETFLIX.COM", 12.99m), (new DateOnly(2026, 1, 5), "NETFLIX.COM", 12.99m));

        var detection = DetectionAssembly.Assemble(series, ItemMatch(item), "det-12");

        Assert.Equal(RecurrenceConfidence.High, detection!.Confidence);
    }

    [Fact]
    public void Assemble_DetectsARentPaidByTransfer_LikeAnyOtherFixedExpense()
    {
        // Spec 9.6's third special case: transfers aren't excluded — the whole pipeline
        // (ConceptGrouping -> SeriesClassifier -> DetectionAssembly) needs no special-casing
        // for them at all, since ConceptGrouping already strips "TRANSFERENCIA A" as an
        // ordinary prefix, same as any other boilerplate.
        var movements = new[]
        {
            new Movement(new DateOnly(2025, 11, 1), "TRANSFERENCIA A MARIA LOPEZ", -650.00m),
            new Movement(new DateOnly(2025, 12, 1), "TRANSFERENCIA A MARIA LOPEZ", -650.00m),
            new Movement(new DateOnly(2026, 1, 1), "TRANSFERENCIA A MARIA LOPEZ", -650.00m),
        };

        var group = Assert.Single(ConceptGrouping.Group(movements));
        Assert.Equal("MARIA LOPEZ", group.NormalizedConcept);

        var series = Assert.Single(SeriesSplitting.Split(group));
        var detection = DetectionAssembly.Assemble(series, catalogMatch: null, "det-rent");

        Assert.Equal("Maria Lopez", detection!.Name);
        Assert.Equal(AmountMode.Fixed, detection.AmountMode);
        Assert.Equal(650.00m, detection.Amount);
        Assert.Equal(RecurrenceConfidence.High, detection.Confidence);
    }

    [Fact]
    public void Assemble_IncludesEveryChargeInMovements()
    {
        var series = Series(
            (new DateOnly(2025, 11, 5), "NETFLIX.COM", 12.99m),
            (new DateOnly(2025, 12, 5), "NETFLIX.COM", 12.99m),
            (new DateOnly(2026, 1, 5), "NETFLIX.COM", 12.99m));

        var detection = DetectionAssembly.Assemble(series, catalogMatch: null, "det-13");

        Assert.Equal(3, detection!.Movements.Count);
    }
}

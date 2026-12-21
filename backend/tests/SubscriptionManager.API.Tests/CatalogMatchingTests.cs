// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="CatalogMatching"/> (spec 9.6's catalog step), against the real embedded catalog plus a few synthetic documents for edge cases.</summary>
public class CatalogMatchingTests
{
    private readonly CatalogDocument _catalog = new CatalogService().Document;

    private static CatalogItem Item(string id, params string[] patterns) =>
        new(id, id, [], ExpenseKind.Other, 1, IntervalUnit.Month, AmountMode.Fixed, null, null, false, "#000000", "receipt", patterns);

    private static CatalogKindHint Hint(params string[] patterns) => new(ExpenseKind.Insurance, 1, IntervalUnit.Year, null, "shield", patterns);

    [Fact]
    public void Match_PicksTheLongestPattern_SoMovistarPlusBeatsMovistar()
    {
        var match = CatalogMatching.Match("MOVISTAR PLUS SUSCRIPCION", _catalog);

        Assert.Equal("movistar-plus", match?.Item?.Id);
        Assert.Equal("MOVISTAR PLUS", match?.Pattern);
    }

    [Fact]
    public void Match_PrefersTheMoreSpecificGooglePattern_OverTheGenericPrefix()
    {
        var match = CatalogMatching.Match("GOOGLE *GOOGLE STORAGE", _catalog);

        Assert.Equal("google-one", match?.Item?.Id);
    }

    [Fact]
    public void Match_FallsBackToTheGenericGooglePrefix_WhenNothingMoreSpecificMatches()
    {
        var match = CatalogMatching.Match("GOOGLE *SOME OTHER APP", _catalog);

        Assert.Equal("google", match?.Item?.Id);
    }

    [Fact]
    public void Match_AsteriskPattern_OnlyMatchesAsAPrefix_NotAnywhereInTheConcept()
    {
        var match = CatalogMatching.Match("PAGO GOOGLE *MUSIC APP XYZ", _catalog);

        Assert.Null(match);
    }

    [Fact]
    public void Match_RequiresAWholeWord_ForAShortPattern()
    {
        Assert.Null(CatalogMatching.Match("GYMNASIUM CLASES DE BAILE", _catalog));
        Assert.Equal("gimnasio", CatalogMatching.Match("GYM FITNESS CENTER", _catalog)?.Item?.Id);
    }

    [Fact]
    public void Match_FallsBackToAKindHint_WhenNoItemMatches()
    {
        var match = CatalogMatching.Match("MAPFRE SEGUROS SA", _catalog);

        Assert.Null(match?.Item);
        Assert.Equal(ExpenseKind.Insurance, match?.KindHint?.Kind);
    }

    [Fact]
    public void Match_PrefersAnItem_OverAKindHint_EvenWhenTheHintsPatternIsLonger()
    {
        var catalog = new CatalogDocument(1, [Item("axa-hogar", "AXA")], [Hint("AXA SEGUROS")]);

        var match = CatalogMatching.Match("AXA SEGUROS HOGAR", catalog);

        Assert.Equal("axa-hogar", match?.Item?.Id);
    }

    [Fact]
    public void Match_ReturnsNull_WhenNothingMatchesAtAll()
    {
        Assert.Null(CatalogMatching.Match("UN CONCEPTO CUALQUIERA", _catalog));
    }

    [Fact]
    public void DisambiguateLuzOrGas_SwitchesToGas_WhenTheLeftoverTextSaysSo()
    {
        // Only "IBERDROLA" (a luz pattern) matches here — neither of gas's own patterns
        // ("NATURGY", "GAS NATURAL") appear, so the initial match genuinely lands on luz.
        const string concept = "IBERDROLA COMERCIALIZADORA GAS SA";
        var match = CatalogMatching.Match(concept, _catalog)!;
        Assert.Equal("luz", match.Item?.Id);

        var result = CatalogMatching.DisambiguateLuzOrGas(match, concept, _catalog);

        Assert.Equal("gas", result?.Id);
    }

    [Fact]
    public void DisambiguateLuzOrGas_StaysOnLuz_WhenTheLeftoverTextMentionsElectricity()
    {
        // "Gas & Power" is itself luz's own pattern (the regulated-tariff brand) — the leftover still says electricity.
        const string concept = "GAS & POWER ELECTRICIDAD SA";
        var match = CatalogMatching.Match(concept, _catalog)!;
        Assert.Equal("luz", match.Item?.Id);

        var result = CatalogMatching.DisambiguateLuzOrGas(match, concept, _catalog);

        Assert.Equal("luz", result?.Id);
    }

    [Fact]
    public void DisambiguateLuzOrGas_KeepsTheOriginalItem_WhenTheLeftoverGivesNoHint()
    {
        var match = CatalogMatching.Match("IBERDROLA SA", _catalog)!;

        var result = CatalogMatching.DisambiguateLuzOrGas(match, "IBERDROLA SA", _catalog);

        Assert.Equal("luz", result?.Id);
    }

    [Fact]
    public void DisambiguateLuzOrGas_DoesNothing_ForItemsThatAreNotLuzOrGas()
    {
        var match = CatalogMatching.Match("NETFLIX.COM", _catalog)!;

        var result = CatalogMatching.DisambiguateLuzOrGas(match, "NETFLIX.COM", _catalog);

        Assert.Equal("netflix", result?.Id);
    }

    [Fact]
    public void ApplyCatalogConfidenceBump_UpgradesToHigh_ForARegularCatalogMatchWithTwoOrMoreCharges()
    {
        var match = CatalogMatching.Match("NETFLIX.COM", _catalog);

        var confidence = CatalogMatching.ApplyCatalogConfidenceBump(RecurrenceConfidence.Medium, chargeCount: 2, isRegular: true, match);

        Assert.Equal(RecurrenceConfidence.High, confidence);
    }

    [Fact]
    public void ApplyCatalogConfidenceBump_NeverUpgradesAnIrregularSeries()
    {
        var match = CatalogMatching.Match("NETFLIX.COM", _catalog);

        var confidence = CatalogMatching.ApplyCatalogConfidenceBump(RecurrenceConfidence.NotLikelyFixed, chargeCount: 3, isRegular: false, match);

        Assert.Equal(RecurrenceConfidence.NotLikelyFixed, confidence);
    }

    [Fact]
    public void ApplyCatalogConfidenceBump_LeavesConfidenceUnchanged_WithoutACatalogMatch()
    {
        var confidence = CatalogMatching.ApplyCatalogConfidenceBump(RecurrenceConfidence.Medium, chargeCount: 3, isRegular: true, match: null);

        Assert.Equal(RecurrenceConfidence.Medium, confidence);
    }
}

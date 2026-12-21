// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="AnnualSuggestions"/> (spec 9.7).</summary>
public class AnnualSuggestionsTests
{
    private readonly CatalogDocument _catalog = new CatalogService().Document;

    private static Movement Movement(int year, int month, int day) => new(new DateOnly(year, month, day), "CONCEPTO", -10m);

    [Fact]
    public void Suggest_ReturnsNothing_WhenThePeriodCoversAFullYearOrMore()
    {
        var movements = new[] { Movement(2025, 1, 15), Movement(2026, 1, 10) };

        var result = AnnualSuggestions.Suggest(movements, new HashSet<string>(), _catalog);

        Assert.Empty(result.Items);
        Assert.Equal(13, result.CoveredMonths);
    }

    [Fact]
    public void Suggest_ListsEverySuggestIfMissingItem_WhenThePeriodIsShortAndNothingWasDetected()
    {
        var movements = new[] { Movement(2026, 1, 5), Movement(2026, 6, 20) };

        var result = AnnualSuggestions.Suggest(movements, new HashSet<string>(), _catalog);

        Assert.Equal(6, result.CoveredMonths);
        Assert.Equal(new[] { "amazon-prime", "seguro-hogar", "seguro-coche", "ibi", "circulacion" }.Order(), result.Items.Select(item => item.Id).Order());
    }

    [Fact]
    public void Suggest_ExcludesItemsThatWereAlreadyDetected()
    {
        var movements = new[] { Movement(2026, 1, 5), Movement(2026, 6, 20) };
        var detected = new HashSet<string> { "seguro-hogar", "ibi" };

        var result = AnnualSuggestions.Suggest(movements, detected, _catalog);

        Assert.DoesNotContain(result.Items, item => item.Id is "seguro-hogar" or "ibi");
        Assert.Contains(result.Items, item => item.Id == "amazon-prime");
    }

    [Fact]
    public void Suggest_NeverSuggestsAnItemWithoutSuggestIfMissing()
    {
        var movements = new[] { Movement(2026, 1, 5), Movement(2026, 2, 10) };

        var result = AnnualSuggestions.Suggest(movements, new HashSet<string>(), _catalog);

        Assert.DoesNotContain(result.Items, item => item.Id == "netflix");
    }

    [Fact]
    public void Suggest_CountsASinglePartialMonthAsOne()
    {
        var movements = new[] { Movement(2026, 3, 1), Movement(2026, 3, 28) };

        var result = AnnualSuggestions.Suggest(movements, new HashSet<string>(), _catalog);

        Assert.Equal(1, result.CoveredMonths);
    }

    [Fact]
    public void Suggest_ReturnsNothing_ForAnEmptySession()
    {
        var result = AnnualSuggestions.Suggest([], new HashSet<string>(), _catalog);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.CoveredMonths);
    }
}

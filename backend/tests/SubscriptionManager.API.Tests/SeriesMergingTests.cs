// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="SeriesMerging"/> (spec 9.6: "une grupos distintos solo si coinciden con el mismo elemento del catalogo y juntos forman una unica serie regular").</summary>
public class SeriesMergingTests
{
    private static CatalogItem CatalogItem(string id) =>
        new(id, id, [], ExpenseKind.Other, 1, IntervalUnit.Month, AmountMode.Fixed, null, null, false, "#000000", "receipt", []);

    private static Movement Charge(int year, int month, int day, decimal amount) => new(new DateOnly(year, month, day), "CONCEPTO", -amount);

    private static ChargeSeries Series(params (int Year, int Month, int Day, decimal Amount)[] charges) =>
        new(charges.Select(c => Charge(c.Year, c.Month, c.Day, c.Amount)).ToList());

    [Fact]
    public void MergeByCatalog_MergesTwoSeries_WhenTogetherTheyFormARegularMonthlySeries()
    {
        // The bank renamed the concept mid-period: first half under one wording, second half under another — both matched the same catalog item.
        var firstHalf = Series((2025, 10, 5, 12.99m), (2025, 11, 5, 12.99m));
        var secondHalf = Series((2025, 12, 5, 12.99m), (2026, 1, 5, 12.99m));
        var item = CatalogItem("netflix");

        var merged = SeriesMerging.MergeByCatalog([(firstHalf, item), (secondHalf, item)]);

        var result = Assert.Single(merged);
        Assert.Equal(4, result.Series.Charges.Count);
        Assert.Same(item, result.Item);
    }

    [Fact]
    public void MergeByCatalog_LeavesSeriesSeparate_WhenCombiningThemWouldNotBeRegular()
    {
        // Two genuinely different Apple subscriptions, same catalog item, incompatible days.
        var first = Series((2025, 10, 5, 4.99m), (2025, 11, 5, 4.99m), (2025, 12, 5, 4.99m));
        var second = Series((2025, 10, 20, 9.99m), (2025, 11, 20, 9.99m));
        var item = CatalogItem("apple");

        var merged = SeriesMerging.MergeByCatalog([(first, item), (second, item)]);

        Assert.Equal(2, merged.Count);
        Assert.Contains(merged, s => s.Series.Charges.Count == 3);
        Assert.Contains(merged, s => s.Series.Charges.Count == 2);
        Assert.All(merged, s => Assert.Same(item, s.Item));
    }

    [Fact]
    public void MergeByCatalog_NeverMergesAcrossDifferentCatalogItems()
    {
        var netflixSeries = Series((2025, 10, 5, 12.99m), (2025, 11, 5, 12.99m));
        var spotifySeries = Series((2025, 10, 6, 9.99m), (2025, 11, 6, 9.99m));

        var merged = SeriesMerging.MergeByCatalog([(netflixSeries, CatalogItem("netflix")), (spotifySeries, CatalogItem("spotify"))]);

        Assert.Equal(2, merged.Count);
        Assert.Contains(merged, s => s.Item?.Id == "netflix");
        Assert.Contains(merged, s => s.Item?.Id == "spotify");
    }

    [Fact]
    public void MergeByCatalog_NeverMergesByABareKindHint_EvenIfTheCombinationWouldBeRegular()
    {
        var homeInsurance = Series((2025, 10, 5, 300.00m));
        var carInsurance = Series((2026, 10, 5, 300.00m));

        // No CatalogItem at all — only a kindHint-level match (represented as a null item here).
        var merged = SeriesMerging.MergeByCatalog([(homeInsurance, null), (carInsurance, null)]);

        Assert.Equal(2, merged.Count);
        Assert.All(merged, s => Assert.Null(s.Item));
    }

    [Fact]
    public void MergeByCatalog_LeavesALoneCatalogMatch_Untouched()
    {
        var series = Series((2025, 10, 5, 12.99m), (2025, 11, 5, 12.99m));
        var item = CatalogItem("netflix");

        var merged = SeriesMerging.MergeByCatalog([(series, item)]);

        var result = Assert.Single(merged);
        Assert.Same(series, result.Series);
        Assert.Same(item, result.Item);
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Demo;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests of <see cref="DemoDataset.Build"/> itself (spec 11.4, Fase 7 mini-fase A) —
/// <see cref="DemoDatasetTests"/> covers the "no shift at all" case end to end against the
/// spec's own numbers; this one specifically exercises the date-shifting math spec 11.4 asks
/// for, which a zero shift can't tell apart from doing nothing.
/// </summary>
public class DemoDatasetBuildTests
{
    private readonly CatalogDocument _catalog = new CatalogService().Document;

    [Fact]
    public void Build_ShiftsAnAnchorDate_ByTheDifferenceFromTheReferenceDate()
    {
        var today = DemoDataset.ReferenceDate.AddDays(10);

        var seeds = DemoDataset.Build(today, _catalog);
        var netflix = seeds.Single(seed => seed.Expense.Name == "Netflix");

        Assert.Equal(new DateOnly(2026, 12, 28), netflix.Expense.AnchorDate); // 2026-12-18 + 10 days
    }

    [Fact]
    public void Build_ShiftsAPromoEndDate()
    {
        var today = DemoDataset.ReferenceDate.AddDays(10);

        var seeds = DemoDataset.Build(today, _catalog);
        var fibra = seeds.Single(seed => seed.Expense.Name == "Fibra y móvil");

        Assert.Equal(new DateOnly(2027, 1, 11), fibra.Expense.PromoEndDate); // 2027-01-01 + 10 days
        Assert.Equal(55.00m, fibra.Expense.PriceAfterPromo);
    }

    [Fact]
    public void Build_ShiftsEveryHistoricalChargeDate_AndThePriceChangesChangedAt()
    {
        var today = DemoDataset.ReferenceDate.AddDays(10);

        var seeds = DemoDataset.Build(today, _catalog);
        var seguroHogar = seeds.Single(seed => seed.Expense.Name == "Seguro de hogar");

        Assert.Equal(4, seguroHogar.Charges.Count);
        Assert.Equal(new DateOnly(2023, 1, 25), seguroHogar.Charges[0].Date); // 2023-01-15 + 10 days
        Assert.Equal(new DateOnly(2026, 1, 25), seguroHogar.Charges[^1].Date); // 2026-01-15 + 10 days

        Assert.NotNull(seguroHogar.PriceChange);
        Assert.Equal(new DateTime(2026, 1, 25), seguroHogar.PriceChange.ChangedAt);
    }

    [Fact]
    public void Build_AppliesNoShiftAtAll_WhenTodayIsTheReferenceDateItself()
    {
        var seeds = DemoDataset.Build(DemoDataset.ReferenceDate, _catalog);
        var netflix = seeds.Single(seed => seed.Expense.Name == "Netflix");

        Assert.Equal(new DateOnly(2026, 12, 18), netflix.Expense.AnchorDate);
    }

    [Fact]
    public void Build_SetsCatalogIdAccentColorAndIcon_FromTheRealCatalogItem()
    {
        var seeds = DemoDataset.Build(DemoDataset.ReferenceDate, _catalog);
        var netflix = seeds.Single(seed => seed.Expense.Name == "Netflix");
        var catalogItem = _catalog.Items.Single(item => item.Id == "netflix");

        Assert.Equal("netflix", netflix.Expense.CatalogId);
        Assert.Equal(catalogItem.AccentColor, netflix.Expense.AccentColor);
        Assert.Equal(catalogItem.Icon, netflix.Expense.Icon);
    }

    [Fact]
    public void Build_MarksEveryExpenseAsDemo()
    {
        var seeds = DemoDataset.Build(DemoDataset.ReferenceDate, _catalog);

        Assert.Equal(14, seeds.Count);
        Assert.All(seeds, seed => Assert.True(seed.Expense.IsDemo));
    }
}

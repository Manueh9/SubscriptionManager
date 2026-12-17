// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>Tests of <see cref="CatalogService"/> loading the real embedded catalog.es.json (spec 10.1-10.3).</summary>
public class CatalogServiceTests
{
    private readonly CatalogDocument _document = new CatalogService().Document;

    [Fact]
    public void Load_ReadsTheEmbeddedResource_WithAllThirtyThreeItems()
    {
        Assert.Equal(1, _document.Version);
        Assert.Equal(33, _document.Items.Count);
        Assert.Equal(2, _document.KindHints.Count);
    }

    [Fact]
    public void Load_EveryItemHasAUniqueId() =>
        Assert.Equal(_document.Items.Count, _document.Items.Select(item => item.Id).Distinct().Count());

    [Fact]
    public void Load_Netflix_HasTheExpectedDefaults()
    {
        var netflix = _document.Items.Single(item => item.Id == "netflix");

        Assert.Equal("Netflix", netflix.Name);
        Assert.Equal(ExpenseKind.Subscription, netflix.Kind);
        Assert.Equal(1, netflix.IntervalCount);
        Assert.Equal(IntervalUnit.Month, netflix.IntervalUnit);
        Assert.Equal(AmountMode.Fixed, netflix.AmountMode);
        Assert.Null(netflix.Notice);
        Assert.True(netflix.Verified); // not in spec 10.3's "sin contrastar" list -> defaults true
        Assert.Contains("NETFLIX", netflix.BankPatterns);
    }

    [Fact]
    public void Load_AmazonPrime_IsMarkedUnverified_AndSuggestIfMissing()
    {
        var amazonPrime = _document.Items.Single(item => item.Id == "amazon-prime");

        Assert.False(amazonPrime.Verified);
        Assert.True(amazonPrime.SuggestIfMissing);
    }

    [Fact]
    public void Load_SeguroHogar_HasTheOneMonthNoticeDefault()
    {
        var seguroHogar = _document.Items.Single(item => item.Id == "seguro-hogar");

        Assert.Equal(ExpenseKind.Insurance, seguroHogar.Kind);
        Assert.NotNull(seguroHogar.Notice);
        Assert.Equal(1, seguroHogar.Notice.Amount);
        Assert.Equal(NoticeUnit.Month, seguroHogar.Notice.Unit);
    }

    [Fact]
    public void Load_Colegio_HasTheSeptemberToJuneActiveMonthsMask()
    {
        const int septemberToJune =
            (1 << 0) | (1 << 1) | (1 << 2) | (1 << 3) | (1 << 4) | (1 << 5) | // Jan-Jun
            (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11); // Sep-Dec

        var colegio = _document.Items.Single(item => item.Id == "colegio");

        Assert.Equal(septemberToJune, colegio.ActiveMonths);
    }

    [Fact]
    public void Load_Apple_IsVariableAmount_ForGroupedCharges()
    {
        var apple = _document.Items.Single(item => item.Id == "apple");

        Assert.Equal(AmountMode.Variable, apple.AmountMode);
    }

    [Fact]
    public void Load_InsuranceKindHint_CarriesTheOneMonthNotice()
    {
        var insuranceHint = _document.KindHints.Single(hint => hint.Kind == ExpenseKind.Insurance);

        Assert.NotNull(insuranceHint.Notice);
        Assert.Contains("MAPFRE", insuranceHint.BankPatterns);
    }

    [Theory]
    [MemberData(nameof(ItemIds))]
    public void Load_EveryItemsDefaults_AreValidForARealRecurringExpense(string id)
    {
        // The real guard this catalog needs: every default it hands out must actually be
        // accepted by RecurringExpense's own validation (EnsureIsValid) — an invalid
        // accentColor/icon/notice here would otherwise only surface once mini-phase C wires
        // catalogId into POST /api/expenses, as a 400 for a user who did nothing wrong.
        var item = _document.Items.Single(i => i.Id == id);

        var expense = new RecurringExpense(
            item.Name,
            item.Kind,
            intervalCount: item.IntervalCount,
            intervalUnit: item.IntervalUnit,
            activeMonths: item.ActiveMonths,
            amountMode: item.AmountMode,
            amount: 10m,
            noticeAmount: item.Notice?.Amount,
            noticeUnit: item.Notice?.Unit,
            accentColor: item.AccentColor,
            icon: item.Icon);

        Assert.Equal(item.AccentColor, expense.AccentColor);
        Assert.Equal(item.Icon, expense.Icon);
    }

    public static TheoryData<string> ItemIds()
    {
        var data = new TheoryData<string>();

        foreach (var item in new CatalogService().Document.Items)
        {
            data.Add(item.Id);
        }

        return data;
    }

    // Spec 7.3: GET /api/catalog?q=...

    [Fact]
    public void Search_ReturnsEveryItem_WhenTheQueryIsNullOrBlank()
    {
        var service = new CatalogService();

        Assert.Equal(_document.Items.Count, service.Search(null).Count);
        Assert.Equal(_document.Items.Count, service.Search("   ").Count);
    }

    [Fact]
    public void Search_MatchesTheName_IgnoringCase()
    {
        var service = new CatalogService();

        var results = service.Search("netflix");

        Assert.Contains(results, item => item.Id == "netflix");
    }

    [Fact]
    public void Search_MatchesTheName_IgnoringAccents()
    {
        var service = new CatalogService();

        // "Impuesto de circulación" -> query without the accent still has to match.
        var results = service.Search("circulacion");

        Assert.Contains(results, item => item.Id == "circulacion");
    }

    [Fact]
    public void Search_MatchesAnAlias()
    {
        var service = NewSyntheticService(NewItem("hbo-max", "HBO Max", aliases: ["Max"]), NewItem("netflix", "Netflix"));

        var results = service.Search("max");

        Assert.Contains(results, item => item.Id == "hbo-max");
    }

    [Fact]
    public void Search_CapsAtTenResults()
    {
        var items = Enumerable.Range(1, 15).Select(n => NewItem($"item-{n}", $"Servicio {n}")).ToArray();
        var service = NewSyntheticService(items);

        Assert.Equal(10, service.Search("servicio").Count);
    }

    [Fact]
    public void FindById_IsCaseInsensitive()
    {
        var service = new CatalogService();

        Assert.NotNull(service.FindById("NETFLIX"));
    }

    [Fact]
    public void FindById_ReturnsNull_WhenNoItemHasThatId()
    {
        var service = new CatalogService();

        Assert.Null(service.FindById("does-not-exist"));
    }

    private static CatalogService NewSyntheticService(params CatalogItem[] items) =>
        new(new CatalogDocument(1, items, []));

    private static CatalogItem NewItem(string id, string name, IReadOnlyList<string>? aliases = null) => new(
        id, name, aliases ?? [], ExpenseKind.Subscription, 1, IntervalUnit.Month, AmountMode.Fixed,
        ActiveMonths: null, Notice: null, SuggestIfMissing: false, AccentColor: "#000000", Icon: "play", BankPatterns: []);
}

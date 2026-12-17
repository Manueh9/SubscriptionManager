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
}

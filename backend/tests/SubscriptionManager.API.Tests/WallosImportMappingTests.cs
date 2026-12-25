// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.Json;
using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Wallos;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of the Wallos mapping engine (spec 11.2, Fase 6 mini-fase C).</summary>
public class WallosImportMappingTests
{
    private static CatalogItem Item(string id, string name, ExpenseKind kind, params string[] aliases) =>
        new(id, name, aliases, kind, 1, IntervalUnit.Month, AmountMode.Fixed, null, null, false, "#112233", "play", []);

    private static readonly CatalogDocument Catalog = new(1, [Item("netflix", "Netflix", ExpenseKind.Subscription, "Netflix Premium")], []);

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement;

    // ---- WallosJsonParsing ----

    [Fact]
    public void Parse_ReadsABareArray()
    {
        var subscriptions = WallosJsonParsing.Parse(Parse("""[{"Name":"Netflix"},{"Name":"Spotify"}]"""));

        Assert.Equal(2, subscriptions.Count);
    }

    [Fact]
    public void Parse_ReadsASubscriptionsWrapperObject()
    {
        var subscriptions = WallosJsonParsing.Parse(Parse("""{"subscriptions":[{"name":"Netflix"}]}"""));

        Assert.Single(subscriptions);
    }

    [Fact]
    public void Parse_ReturnsEmpty_ForAnUnrecognizedShape()
    {
        var subscriptions = WallosJsonParsing.Parse(Parse("""{"somethingElse":true}"""));

        Assert.Empty(subscriptions);
    }

    [Fact]
    public void Parse_ReadsKeysCaseInsensitively_FromEitherFormat()
    {
        var subscriptions = WallosJsonParsing.Parse(Parse("""[{"NAME":"Netflix","PRICE":"12.99"}]"""));

        var subscription = Assert.Single(subscriptions);
        Assert.Equal("Netflix", subscription.Name);
        Assert.Equal("12.99", subscription.Price);
    }

    [Fact]
    public void Parse_ReadsFormatBsInactiveAsABoolean()
    {
        var subscriptions = WallosJsonParsing.Parse(Parse("""[{"name":"Netflix","inactive":true}]"""));

        Assert.True(Assert.Single(subscriptions).Inactive);
    }

    // ---- WallosAmountMapping ----

    [Fact]
    public void AmountMapping_ParsesTheAmount_WithNoWarning_WhenNoCurrencySignalIsPresent()
    {
        var (amount, warning) = WallosAmountMapping.Resolve("12.99", currencyField: null);

        Assert.Equal(12.99m, amount);
        Assert.Null(warning);
    }

    [Fact]
    public void AmountMapping_NoWarning_ForEuros()
    {
        var (amount, warning) = WallosAmountMapping.Resolve("12.99 €", currencyField: null);

        Assert.Equal(12.99m, amount);
        Assert.Null(warning);
    }

    [Fact]
    public void AmountMapping_FlagsADollarSign_AsUsd()
    {
        var (amount, warning) = WallosAmountMapping.Resolve("$9.99", currencyField: null);

        Assert.Equal(9.99m, amount);
        Assert.Equal("Importe en otra moneda (USD): revísalo", warning);
    }

    [Fact]
    public void AmountMapping_FlagsTheExplicitCurrencyField_OverTheTextItself()
    {
        var (_, warning) = WallosAmountMapping.Resolve("9.99", currencyField: "GBP");

        Assert.Equal("Importe en otra moneda (GBP): revísalo", warning);
    }

    // ---- WallosCycleMapping ----

    [Theory]
    [InlineData("Daily", 1, IntervalUnit.Day)]
    [InlineData("Weekly", 1, IntervalUnit.Week)]
    [InlineData("Monthly", 1, IntervalUnit.Month)]
    [InlineData("Yearly", 1, IntervalUnit.Year)]
    [InlineData("Annually", 1, IntervalUnit.Year)]
    [InlineData("Biweekly", 2, IntervalUnit.Week)]
    [InlineData("Bimonthly", 2, IntervalUnit.Month)]
    [InlineData("Quarterly", 3, IntervalUnit.Month)]
    [InlineData("Semi-annual", 6, IntervalUnit.Month)]
    public void CycleMapping_ResolvesEveryNamedPaymentCycle(string text, int expectedCount, IntervalUnit expectedUnit)
    {
        var (count, unit, warning) = WallosCycleMapping.Resolve(text, null, null);

        Assert.Equal(expectedCount, count);
        Assert.Equal(expectedUnit, unit);
        Assert.Null(warning);
    }

    [Fact]
    public void CycleMapping_ResolvesAnEveryNPaymentCycle()
    {
        var (count, unit, warning) = WallosCycleMapping.Resolve("Every 3 Months", null, null);

        Assert.Equal(3, count);
        Assert.Equal(IntervalUnit.Month, unit);
        Assert.Null(warning);
    }

    [Fact]
    public void CycleMapping_FlagsAnUnrecognizedPaymentCycle()
    {
        var (count, unit, warning) = WallosCycleMapping.Resolve("Whenever I feel like it", null, null);

        Assert.Equal(1, count);
        Assert.Equal(IntervalUnit.Month, unit);
        Assert.Equal(WallosCycleMapping.UnrecognizedCycleWarning, warning);
    }

    [Fact]
    public void CycleMapping_ResolvesFormatBsCycleAndFrequencyPair()
    {
        var (count, unit, warning) = WallosCycleMapping.Resolve(null, "months", "3");

        Assert.Equal(3, count);
        Assert.Equal(IntervalUnit.Month, unit);
        Assert.Null(warning);
    }

    [Fact]
    public void CycleMapping_FlagsAnUnrecognizedFormatBCycle()
    {
        var (count, unit, warning) = WallosCycleMapping.Resolve(null, "fortnights", "1");

        Assert.Equal(1, count);
        Assert.Equal(IntervalUnit.Month, unit);
        Assert.Equal(WallosCycleMapping.UnrecognizedCycleWarning, warning);
    }

    [Fact]
    public void CycleMapping_FlagsAMissingCycleAltogether()
    {
        var (_, _, warning) = WallosCycleMapping.Resolve(null, null, null);

        Assert.Equal(WallosCycleMapping.UnrecognizedCycleWarning, warning);
    }

    // ---- WallosDateParsing ----

    [Theory]
    [InlineData("2027-01-15", 2027, 1, 15)]
    [InlineData("15/01/2027", 2027, 1, 15)]
    public void DateParsing_ParsesRecognizedFormats(string text, int year, int month, int day)
    {
        Assert.Equal(new DateOnly(year, month, day), WallosDateParsing.TryParseDate(text));
    }

    [Fact]
    public void DateParsing_ReturnsNull_ForUnrecognizedText()
    {
        Assert.Null(WallosDateParsing.TryParseDate("not a date"));
    }

    [Fact]
    public void DateParsing_ReturnsNull_ForNullOrBlank()
    {
        Assert.Null(WallosDateParsing.TryParseDate(null));
        Assert.Null(WallosDateParsing.TryParseDate("  "));
    }

    // ---- WallosStatusMapping ----

    [Fact]
    public void StatusMapping_IsActive_WhenNothingSaysOtherwise()
    {
        Assert.Equal(ExpenseStatus.Active, WallosStatusMapping.Resolve(null, null, null));
    }

    [Fact]
    public void StatusMapping_IsCancelled_WhenStateIsNotEnabled()
    {
        Assert.Equal(ExpenseStatus.Cancelled, WallosStatusMapping.Resolve("Disabled", null, null));
    }

    [Fact]
    public void StatusMapping_IsActive_WhenStateIsEnabled()
    {
        Assert.Equal(ExpenseStatus.Active, WallosStatusMapping.Resolve("Enabled", null, null));
    }

    [Fact]
    public void StatusMapping_IsCancelled_WhenActiveIsNotYes()
    {
        Assert.Equal(ExpenseStatus.Cancelled, WallosStatusMapping.Resolve(null, "No", null));
    }

    [Fact]
    public void StatusMapping_IsCancelled_WhenInactiveIsTrue()
    {
        Assert.Equal(ExpenseStatus.Cancelled, WallosStatusMapping.Resolve(null, null, true));
    }

    // ---- WallosKindMapping ----

    [Fact]
    public void KindMapping_MatchesACatalogItem_ByExactNormalizedName()
    {
        var (kind, accentColor, icon, catalogId) = WallosKindMapping.Resolve("netflix", null, Catalog);

        Assert.Equal(ExpenseKind.Subscription, kind);
        Assert.Equal("#112233", accentColor);
        Assert.Equal("play", icon);
        Assert.Equal("netflix", catalogId);
    }

    [Fact]
    public void KindMapping_MatchesACatalogItem_ByAlias()
    {
        var (_, _, _, catalogId) = WallosKindMapping.Resolve("Netflix Premium", null, Catalog);

        Assert.Equal("netflix", catalogId);
    }

    [Fact]
    public void KindMapping_DoesNotMatch_OnAPartialNameOnly()
    {
        // "coincide" means an exact match, not CatalogService.Search's substring behavior.
        var (_, _, _, catalogId) = WallosKindMapping.Resolve("My Netflix Account", null, Catalog);

        Assert.Null(catalogId);
    }

    [Theory]
    [InlineData("insurance", ExpenseKind.Insurance)]
    [InlineData("seguro", ExpenseKind.Insurance)]
    [InlineData("utilities", ExpenseKind.Utility)]
    [InlineData("suministro", ExpenseKind.Utility)]
    [InlineData("tax", ExpenseKind.Tax)]
    [InlineData("something-else", ExpenseKind.Subscription)]
    [InlineData(null, ExpenseKind.Subscription)]
    public void KindMapping_FallsBackToTheCategoryHeuristic_WhenNoCatalogItemMatches(string? category, ExpenseKind expectedKind)
    {
        var (kind, accentColor, icon, catalogId) = WallosKindMapping.Resolve("Some Unknown Service", category, Catalog);

        Assert.Equal(expectedKind, kind);
        Assert.Null(accentColor);
        Assert.Null(icon);
        Assert.Null(catalogId);
    }

    // ---- WallosImportMapping (the whole pipeline) ----

    [Fact]
    public void ParseAndMap_MapsEveryFieldOfARealisticFormatASubscription()
    {
        const string json = """
            [{
              "Name": "Netflix",
              "Price": "$12.99",
              "Payment Cycle": "Monthly",
              "Next Payment": "2027-02-15",
              "State": "Enabled",
              "Active": "Yes",
              "Notes": "Shared with family",
              "URL": "https://netflix.com",
              "Category": "entertainment"
            }]
            """;

        var candidates = WallosImportMapping.ParseAndMap(Parse(json), Catalog);

        var candidate = Assert.Single(candidates);
        Assert.Equal("Netflix", candidate.Name);
        Assert.Equal(ExpenseKind.Subscription, candidate.Kind);
        Assert.Equal("netflix", candidate.CatalogId);
        Assert.Equal(1, candidate.IntervalCount);
        Assert.Equal(IntervalUnit.Month, candidate.IntervalUnit);
        Assert.Equal(12.99m, candidate.Amount);
        Assert.Equal(new DateOnly(2027, 2, 15), candidate.AnchorDate);
        Assert.Equal(ExpenseStatus.Active, candidate.Status);
        Assert.Equal("Shared with family\nhttps://netflix.com", candidate.Description);
        Assert.Single(candidate.Warnings); // the USD amount
    }

    [Fact]
    public void ParseAndMap_MapsAFormatBSubscription_WithNoWarnings()
    {
        const string json = """
            [{
              "name": "Spotify",
              "price": "9.99",
              "currency": "EUR",
              "cycle": "months",
              "frequency": "1",
              "next_payment": "2027-03-01",
              "inactive": false,
              "category": "music"
            }]
            """;

        var candidates = WallosImportMapping.ParseAndMap(Parse(json), Catalog);

        var candidate = Assert.Single(candidates);
        Assert.Equal("Spotify", candidate.Name);
        Assert.Equal(ExpenseStatus.Active, candidate.Status);
        Assert.Empty(candidate.Warnings);
    }
}

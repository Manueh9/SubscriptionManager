// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="AmountParsing"/> (spec 9.5) — every example is one spec 9.5 itself gives.</summary>
public class AmountParsingTests
{
    [Theory]
    [InlineData("1.234,56", ',', 1234.56)]
    [InlineData("-58,40", ',', -58.40)]
    [InlineData("58,40-", ',', -58.40)] // trailing sign
    [InlineData("1,234.56", '.', 1234.56)]
    [InlineData("58.40 €", '.', 58.40)]
    [InlineData("EUR 58,40", ',', 58.40)]
    [InlineData("(58,40)", ',', -58.40)] // accounting negative
    public void TryParseAmountText_ParsesEverySpecExample(string text, char decimalSeparator, decimal expected) =>
        Assert.Equal(expected, AmountParsing.TryParseAmountText(text, decimalSeparator));

    [Fact]
    public void TryParseAmountText_ReturnsNull_ForUnparseableText()
    {
        Assert.Null(AmountParsing.TryParseAmountText("n/d", ','));
    }

    [Fact]
    public void TryParseAmountText_ReturnsNull_ForBlankText()
    {
        Assert.Null(AmountParsing.TryParseAmountText("   ", ','));
    }

    [Fact]
    public void TryParseAmount_RoundsATypedExcelNumber_ToTwoDecimals()
    {
        var cell = new Cell("58.403", Number: 58.403);

        Assert.Equal(58.40m, AmountParsing.TryParseAmount(cell, ','));
    }

    [Fact]
    public void TryParseAmount_ParsesText_WhenNoTypedNumberIsPresent()
    {
        var cell = new Cell("-58,40");

        Assert.Equal(-58.40m, AmountParsing.TryParseAmount(cell, ','));
    }

    [Fact]
    public void TryParseAmount_ReturnsNull_ForAnEmptyCell() => Assert.Null(AmountParsing.TryParseAmount(Cell.Empty, ','));

    [Theory]
    [InlineData(new[] { "1.234,56" }, ',')] // both separators present -> the last one (",") is decimal
    [InlineData(new[] { "1,234.56" }, '.')] // both present -> "." appears last -> decimal
    [InlineData(new[] { "58,40", "120,5" }, ',')] // comma-only, 1-2 trailing digits -> decimal
    [InlineData(new[] { "58.40", "120.5" }, '.')] // dot-only, 1-2 trailing digits -> decimal
    [InlineData(new[] { "1.234", "58,40" }, ',')] // dot-only + exactly 3 digits, but comma elsewhere already proves decimal
    [InlineData(new[] { "1234", "5678" }, ',')] // no evidence at all -> defaults to comma
    public void DetermineDecimalSeparator_FollowsTheSpecRules(string[] columnTexts, char expected) =>
        Assert.Equal(expected, AmountParsing.DetermineDecimalSeparator(columnTexts));
}

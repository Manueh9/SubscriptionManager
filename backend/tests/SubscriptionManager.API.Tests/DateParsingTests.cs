// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="DateParsing"/> (spec 9.5).</summary>
public class DateParsingTests
{
    [Theory]
    [InlineData("2026-11-02")]
    [InlineData("2026/11/02")]
    public void TryParseDateText_ParsesTheIsoShapes_Unambiguously(string text) =>
        Assert.Equal(new DateOnly(2026, 11, 2), DateParsing.TryParseDateText(text, DayMonthOrder.MonthFirst)); // order must not matter for ISO

    [Theory]
    [InlineData("02/11/2026")]
    [InlineData("02-11-2026")]
    [InlineData("02.11.2026")]
    [InlineData("02/11/26")]
    public void TryParseDateText_ParsesEveryListedSeparator_DayFirst(string text) =>
        Assert.Equal(new DateOnly(2026, 11, 2), DateParsing.TryParseDateText(text, DayMonthOrder.DayFirst));

    [Fact]
    public void TryParseDateText_IgnoresATimeComponent()
    {
        Assert.Equal(new DateOnly(2026, 11, 2), DateParsing.TryParseDateText("02/11/2026 10:30:00", DayMonthOrder.DayFirst));
    }

    [Fact]
    public void TryParseDateText_RespectsMonthFirstOrder_WhenToldTo()
    {
        Assert.Equal(new DateOnly(2026, 11, 25), DateParsing.TryParseDateText("11/25/2026", DayMonthOrder.MonthFirst));
    }

    [Fact]
    public void TryParseDateText_RejectsTheTwoDigitYearShortForm_WithNonSlashSeparators()
    {
        // Spec 9.5 only lists "dd/MM/yy" — never "dd-MM-yy" or "dd.MM.yy".
        Assert.Null(DateParsing.TryParseDateText("02-11-26", DayMonthOrder.DayFirst));
    }

    [Fact]
    public void TryParseDateText_ReturnsNull_ForUnrecognizedText()
    {
        Assert.Null(DateParsing.TryParseDateText("not a date", DayMonthOrder.DayFirst));
    }

    [Theory]
    [InlineData("25/11/2026", DayMonthOrder.DayFirst)] // first number > 12 -> must be the day
    [InlineData("11/25/2026", DayMonthOrder.MonthFirst)] // second number > 12 -> must be month/day
    [InlineData("01/02/2026", DayMonthOrder.DayFirst)] // can't tell -> defaults to day-first
    public void DetermineDayMonthOrder_FollowsTheSpecRule(string text, DayMonthOrder expected) =>
        Assert.Equal(expected, DateParsing.DetermineDayMonthOrder([text]));

    [Fact]
    public void DetermineDayMonthOrder_IgnoresIsoValues_WhenScanningForEvidence()
    {
        // The ISO value says nothing about ambiguous day/month order; the second value is
        // the one that actually settles it.
        Assert.Equal(DayMonthOrder.MonthFirst, DateParsing.DetermineDayMonthOrder(["2026-11-02", "11/25/2026"]));
    }

    [Fact]
    public void TryParseExcelSerialDate_RoundTripsARealDate()
    {
        var original = new DateTime(2026, 11, 2);

        var parsed = DateParsing.TryParseExcelSerialDate(original.ToOADate());

        Assert.Equal(DateOnly.FromDateTime(original), parsed);
    }

    [Fact]
    public void TryParseExcelSerialDate_ReturnsNull_ForAnOutOfRangeSerial()
    {
        Assert.Null(DateParsing.TryParseExcelSerialDate(double.MaxValue));
    }

    [Fact]
    public void TryParseDate_UsesTheTypedDate_WhenTheCellAlreadyHasOne()
    {
        var cell = new Cell("2026-11-02", Date: new DateTime(2026, 11, 2));

        Assert.Equal(new DateOnly(2026, 11, 2), DateParsing.TryParseDate(cell, DayMonthOrder.MonthFirst)); // order ignored
    }

    [Fact]
    public void TryParseDate_TriesTheExcelSerialNumber_WhenTheCellIsATypedNumber()
    {
        var serial = new DateTime(2026, 11, 2).ToOADate();
        var cell = new Cell(serial.ToString("F0"), Number: serial);

        Assert.Equal(new DateOnly(2026, 11, 2), DateParsing.TryParseDate(cell, DayMonthOrder.DayFirst));
    }

    [Fact]
    public void TryParseDate_ParsesPlainText_WhenNeitherTypedValueIsPresent()
    {
        var cell = new Cell("02/11/2026");

        Assert.Equal(new DateOnly(2026, 11, 2), DateParsing.TryParseDate(cell, DayMonthOrder.DayFirst));
    }

    [Fact]
    public void TryParseDate_ReturnsNull_ForAnEmptyCell() => Assert.Null(DateParsing.TryParseDate(Cell.Empty, DayMonthOrder.DayFirst));
}

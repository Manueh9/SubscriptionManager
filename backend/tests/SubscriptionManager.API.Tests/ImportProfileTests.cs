// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests of <see cref="ImportProfile"/> — no HTTP server, no database.
/// </summary>
public class ImportProfileTests
{
    private const string ValidSignature = "3856a5a9a9a25ddfc21023e841b74b5cfc48fc2f100b97175244bc03b5e89409";

    private static ImportProfile NewProfile(
        int? amountColumn = 2,
        int? debitColumn = null,
        int? creditColumn = null,
        int? signColumn = null,
        string? dateFormat = null,
        char? decimalSeparator = null) =>
        new(ValidSignature, dateColumn: 0, conceptColumn: 1, amountColumn, debitColumn, creditColumn, signColumn, dateFormat, decimalSeparator);

    [Fact]
    public void Constructor_SetsCreatedAtAndLastUsedAt_ToTheSameInstant()
    {
        var profile = NewProfile();

        Assert.Equal(profile.CreatedAt, profile.LastUsedAt);
    }

    [Fact]
    public void MarkUsed_BumpsLastUsedAt_ButNotCreatedAt()
    {
        var profile = NewProfile();
        var createdAt = profile.CreatedAt;

        profile.MarkUsed();

        Assert.Equal(createdAt, profile.CreatedAt);
        Assert.True(profile.LastUsedAt >= createdAt);
    }

    [Fact]
    public void Constructor_AcceptsDebitAndCreditColumns_InsteadOfAmountColumn()
    {
        var profile = NewProfile(amountColumn: null, debitColumn: 2, creditColumn: 3);

        Assert.Null(profile.AmountColumn);
        Assert.Equal(2, profile.DebitColumn);
        Assert.Equal(3, profile.CreditColumn);
    }

    [Theory]
    [InlineData("not-a-hash")]
    [InlineData("")]
    public void Constructor_Throws_WhenHeaderSignatureIsNotASha256Hash(string signature) =>
        Assert.Throws<ArgumentException>(() => new ImportProfile(signature, dateColumn: 0, conceptColumn: 1, amountColumn: 2));

    [Fact]
    public void Constructor_Throws_WhenDateColumnIsNegative() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ImportProfile(ValidSignature, dateColumn: -1, conceptColumn: 1, amountColumn: 2));

    [Fact]
    public void Constructor_Throws_WhenOnlyDebitColumnIsGiven() =>
        Assert.Throws<ArgumentException>(() => NewProfile(amountColumn: null, debitColumn: 2, creditColumn: null));

    [Fact]
    public void Constructor_Throws_WhenNeitherAmountNorDebitCreditAreGiven() =>
        Assert.Throws<ArgumentException>(() => NewProfile(amountColumn: null));

    [Fact]
    public void Constructor_Throws_WhenBothAmountAndDebitCreditAreGiven() =>
        Assert.Throws<ArgumentException>(() => NewProfile(amountColumn: 2, debitColumn: 3, creditColumn: 4));

    [Fact]
    public void Constructor_Throws_WhenDateFormatIsNotRecognized() =>
        Assert.Throws<ArgumentException>(() => NewProfile(dateFormat: "MM/dd/yyyy"));

    [Theory]
    [InlineData('.')]
    [InlineData(',')]
    public void Constructor_AcceptsEitherDecimalSeparator(char separator)
    {
        var profile = NewProfile(decimalSeparator: separator);

        Assert.Equal(separator, profile.DecimalSeparator);
    }

    [Fact]
    public void Constructor_Throws_WhenDecimalSeparatorIsNotDotOrComma() =>
        Assert.Throws<ArgumentException>(() => NewProfile(decimalSeparator: ';'));
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="ColumnSynonyms"/> (spec 9.4's synonym lists).</summary>
public class ColumnSynonymsTests
{
    [Theory]
    [InlineData(ImportField.Date, "Fecha Valor")]
    [InlineData(ImportField.Concept, "Descripción")]
    [InlineData(ImportField.Amount, "Importe (EUR)")]
    [InlineData(ImportField.Debit, "Débit")]
    [InlineData(ImportField.Credit, "Haber")]
    [InlineData(ImportField.Balance, "Saldo disponible")]
    [InlineData(ImportField.Sign, "D/H")]
    public void Matches_RecognizesEveryFieldsSynonyms(ImportField field, string headerText) =>
        Assert.True(ColumnSynonyms.Matches(field, headerText));

    [Fact]
    public void Matches_IsFalse_ForAnUnrelatedWord() => Assert.False(ColumnSynonyms.Matches(ImportField.Date, "titular"));

    [Theory]
    [InlineData("Concepto")]
    [InlineData("Saldo")]
    public void IsKnownSynonym_RecognizesAnyFieldsSynonym(string headerText) => Assert.True(ColumnSynonyms.IsKnownSynonym(headerText));

    [Fact]
    public void IsKnownSynonym_IsFalse_ForAnUnrelatedWord() => Assert.False(ColumnSynonyms.IsKnownSynonym("titular de la cuenta"));

    [Theory]
    [InlineData("Fecha Operación", true)]
    [InlineData("F. Operación", true)]
    [InlineData("Fecha Valor", false)]
    public void MatchesOperationDateHint_OnlyMatchesTheOperationSynonyms(string headerText, bool expected) =>
        Assert.Equal(expected, ColumnSynonyms.MatchesOperationDateHint(headerText));
}

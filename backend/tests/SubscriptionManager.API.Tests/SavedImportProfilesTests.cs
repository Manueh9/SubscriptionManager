// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="SavedImportProfiles"/> (spec 9.4's "perfiles recordados").</summary>
public class SavedImportProfilesTests
{
    [Fact]
    public void TryFind_ReturnsTheProfile_WhenTheSignatureMatches()
    {
        var header = new[] { new Cell("Fecha"), new Cell("Concepto"), new Cell("Importe") };
        var signature = HeaderSignature.Compute(header);
        var profile = new ImportProfile(signature, dateColumn: 0, conceptColumn: 1, amountColumn: 2);

        var found = SavedImportProfiles.TryFind(signature, [profile]);

        Assert.Same(profile, found);
    }

    [Fact]
    public void TryFind_ReturnsNull_WhenNoProfileMatches()
    {
        var header = new[] { new Cell("Fecha"), new Cell("Concepto"), new Cell("Importe") };
        var otherSignature = HeaderSignature.Compute([new Cell("Otra"), new Cell("Cabecera")]);
        var profile = new ImportProfile(otherSignature, dateColumn: 0, conceptColumn: 1, amountColumn: 2);

        var found = SavedImportProfiles.TryFind(HeaderSignature.Compute(header), [profile]);

        Assert.Null(found);
    }

    [Fact]
    public void ToColumnMapping_CarriesEveryFieldOver_WithHighConfidence()
    {
        var header = new[] { new Cell("Fecha"), new Cell("Concepto"), new Cell("Cargo"), new Cell("Abono") };
        var signature = HeaderSignature.Compute(header);
        var profile = new ImportProfile(
            signature, dateColumn: 0, conceptColumn: 1, debitColumn: 2, creditColumn: 3, dateFormat: "dd/MM/yyyy", decimalSeparator: ',');

        var mapping = SavedImportProfiles.ToColumnMapping(profile);

        Assert.Equal(0, mapping.DateColumn);
        Assert.Equal(1, mapping.ConceptColumn);
        Assert.Equal(2, mapping.DebitColumn);
        Assert.Equal(3, mapping.CreditColumn);
        Assert.Equal("dd/MM/yyyy", mapping.DateFormat);
        Assert.Equal(',', mapping.DecimalSeparator);
        Assert.Equal(ImportConfidence.High, mapping.Confidence);
        Assert.False(mapping.NeedsConfirmation);
    }
}

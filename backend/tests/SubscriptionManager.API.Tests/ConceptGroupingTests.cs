// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="ConceptGrouping"/> (spec 9.6, step 1 and the first half of step 2).</summary>
public class ConceptGroupingTests
{
    [Theory]
    [InlineData("Netflix.com", "NETFLIX.COM")]
    [InlineData("RECIBO IBERDROLA CLIENTE 987654321", "IBERDROLA CLIENTE")]
    [InlineData("ADEUDO SEPA NETFLIX.COM", "NETFLIX.COM")]
    [InlineData("DOMICILIACION SEGUROS MAPFRE", "SEGUROS MAPFRE")]
    [InlineData("COMPRA TARJ. 4532XXXXXXXX1234 SUPERMERCADO EL ARBOL", "SUPERMERCADO EL ARBOL")]
    [InlineData("COMPRA TARJETA BAR LA ESQUINA", "BAR LA ESQUINA")]
    [InlineData("PAGO BIZUM A JUAN PEREZ 01/02", "BIZUM A JUAN PEREZ")]
    [InlineData("TRANSFERENCIA A MARIA LOPEZ", "MARIA LOPEZ")]
    [InlineData("TRANSF. ALQUILER PISO", "ALQUILER PISO")]
    [InlineData("CARGO COMISION MANTENIMIENTO", "COMISION MANTENIMIENTO")]
    [InlineData("Pago Bizum Nómina 01/02/2026", "BIZUM NOMINA")]
    [InlineData("  Netflix   Suscripcion  ", "NETFLIX SUSCRIPCION")]
    public void Normalize_FollowsSpec96Step1(string concept, string expected) =>
        Assert.Equal(expected, ConceptGrouping.Normalize(concept));

    [Fact]
    public void Group_OnlyIncludesCharges_NotPayments()
    {
        var movements = new[]
        {
            new Movement(new DateOnly(2026, 2, 1), "NETFLIX.COM", -12.99m),
            new Movement(new DateOnly(2026, 2, 3), "NOMINA EMPRESA", 1500.00m),
        };

        var groups = ConceptGrouping.Group(movements);

        var group = Assert.Single(groups);
        Assert.Equal("NETFLIX.COM", group.NormalizedConcept);
        Assert.Single(group.Charges);
    }

    [Fact]
    public void Group_CollapsesDifferentlyWordedConcepts_WithTheSameNormalizedForm()
    {
        var movements = new[]
        {
            new Movement(new DateOnly(2026, 1, 15), "RECIBO IBERDROLA 111111111", -45.00m),
            new Movement(new DateOnly(2026, 2, 15), "RECIBO IBERDROLA 222222222", -48.00m),
        };

        var groups = ConceptGrouping.Group(movements);

        var group = Assert.Single(groups);
        Assert.Equal("IBERDROLA", group.NormalizedConcept);
        Assert.Equal(2, group.Charges.Count);
    }

    [Fact]
    public void Group_KeepsTheOriginalNegativeAmountOnEachCharge()
    {
        var movements = new[] { new Movement(new DateOnly(2026, 2, 1), "NETFLIX.COM", -12.99m) };

        var groups = ConceptGrouping.Group(movements);

        Assert.Equal(-12.99m, groups[0].Charges[0].Amount);
    }

    [Fact]
    public void Group_SeparatesConceptsThatNormalizeDifferently()
    {
        var movements = new[]
        {
            new Movement(new DateOnly(2026, 2, 1), "NETFLIX.COM", -12.99m),
            new Movement(new DateOnly(2026, 2, 2), "SPOTIFY", -9.99m),
        };

        var groups = ConceptGrouping.Group(movements);

        Assert.Equal(2, groups.Count);
    }
}

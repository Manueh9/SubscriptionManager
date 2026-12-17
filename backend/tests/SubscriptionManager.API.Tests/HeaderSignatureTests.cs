// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.RegularExpressions;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="HeaderSignature"/> (spec 9.4's "perfiles recordados").</summary>
public class HeaderSignatureTests
{
    [Fact]
    public void Compute_ReturnsA64CharacterHexHash()
    {
        var header = new[] { new Cell("Fecha"), new Cell("Concepto"), new Cell("Importe") };

        Assert.Matches(new Regex("^[0-9a-f]{64}$"), HeaderSignature.Compute(header));
    }

    [Fact]
    public void Compute_IsIdenticalForHeadersThatOnlyDifferByCaseAccentsOrSpacing()
    {
        var original = new[] { new Cell("Fecha Operación"), new Cell("Concepto"), new Cell("Importe") };
        var variant = new[] { new Cell("  fecha   operacion  "), new Cell("CONCEPTO"), new Cell("ímpOrte") };

        Assert.Equal(HeaderSignature.Compute(original), HeaderSignature.Compute(variant));
    }

    [Fact]
    public void Compute_DiffersWhenColumnOrderDiffers()
    {
        var first = new[] { new Cell("Fecha"), new Cell("Importe") };
        var second = new[] { new Cell("Importe"), new Cell("Fecha") };

        Assert.NotEqual(HeaderSignature.Compute(first), HeaderSignature.Compute(second));
    }

    [Fact]
    public void Compute_DiffersWhenAColumnIsAdded()
    {
        var shorter = new[] { new Cell("Fecha"), new Cell("Importe") };
        var longer = new[] { new Cell("Fecha"), new Cell("Importe"), new Cell("Saldo") };

        Assert.NotEqual(HeaderSignature.Compute(shorter), HeaderSignature.Compute(longer));
    }
}

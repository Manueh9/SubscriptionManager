// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.RegularExpressions;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="ChargeDedupKey"/> (spec 9.8's "DedupKey = SHA-256 de fecha|importe|concepto normalizado").</summary>
public class ChargeDedupKeyTests
{
    [Fact]
    public void Compute_ReturnsA64CharacterHexHash()
    {
        var key = ChargeDedupKey.Compute(new DateOnly(2026, 2, 5), 12.99m, "NETFLIX.COM");

        Assert.Matches(new Regex("^[0-9a-f]{64}$"), key);
    }

    [Fact]
    public void Compute_IsIdenticalForConceptsThatOnlyDifferByCaseAccentsOrSpacing()
    {
        var first = ChargeDedupKey.Compute(new DateOnly(2026, 2, 5), 12.99m, "RECIBO IBERDROLA");
        var second = ChargeDedupKey.Compute(new DateOnly(2026, 2, 5), 12.99m, "  recibo   ibérdrola  ");

        Assert.Equal(first, second);
    }

    [Fact]
    public void Compute_DiffersWhenTheDateDiffers()
    {
        var first = ChargeDedupKey.Compute(new DateOnly(2026, 2, 5), 12.99m, "NETFLIX.COM");
        var second = ChargeDedupKey.Compute(new DateOnly(2026, 2, 6), 12.99m, "NETFLIX.COM");

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Compute_DiffersWhenTheAmountDiffers()
    {
        var first = ChargeDedupKey.Compute(new DateOnly(2026, 2, 5), 12.99m, "NETFLIX.COM");
        var second = ChargeDedupKey.Compute(new DateOnly(2026, 2, 5), 13.99m, "NETFLIX.COM");

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Compute_DiffersWhenTheConceptDiffers()
    {
        var first = ChargeDedupKey.Compute(new DateOnly(2026, 2, 5), 12.99m, "NETFLIX.COM");
        var second = ChargeDedupKey.Compute(new DateOnly(2026, 2, 5), 12.99m, "SPOTIFY");

        Assert.NotEqual(first, second);
    }
}

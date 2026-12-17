// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="TextNormalization"/> (spec 9.4's "minusculas, sin tildes, recortados").</summary>
public class TextNormalizationTests
{
    [Theory]
    [InlineData("Fecha Operación", "fecha operacion")]
    [InlineData("  Descripción   ", "descripcion")]
    [InlineData("Importe (EUR)", "importe (eur)")]
    [InlineData("F.   Valor", "f. valor")]
    [InlineData("SALDO", "saldo")]
    public void Normalize_LowercasesStripsAccentsTrimsAndCollapsesWhitespace(string text, string expected) =>
        Assert.Equal(expected, TextNormalization.Normalize(text));
}

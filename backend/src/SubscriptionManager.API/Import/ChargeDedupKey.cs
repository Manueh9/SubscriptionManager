// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.8: "<c>DedupKey</c> = SHA-256 de <c>fecha|importe|concepto normalizado</c>" — the key
/// that lets importing an overlapping statement in a later session skip charges already on
/// record, the same way spec 9.5's same-session file overlap is handled by <see cref="MovementNormalization.Deduplicate"/>.
/// </summary>
public static class ChargeDedupKey
{
    /// <param name="date">The charge's date.</param>
    /// <param name="amount">The charge's amount, as it will be stored on <c>ChargeRecord.Amount</c> — positive.</param>
    /// <param name="concept">The charge's original bank concept — normalized the same way as everywhere else in <c>Import/</c>, not spec 9.6's heavier grouping normalization (references/prefixes stripped), since this is about identity, not grouping.</param>
    public static string Compute(DateOnly date, decimal amount, string concept)
    {
        var normalizedConcept = TextNormalization.Normalize(concept);
        var input = $"{date:yyyy-MM-dd}|{amount.ToString(CultureInfo.InvariantCulture)}|{normalizedConcept}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));

        return Convert.ToHexStringLower(hash);
    }
}

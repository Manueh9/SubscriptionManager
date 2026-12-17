// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Security.Cryptography;
using System.Text;

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.4's "perfiles recordados": the header signature that lets a new file with an
/// identical header reuse a previously-confirmed <c>ImportProfile</c> directly. Stored as a
/// SHA-256 hash (64 hex chars) because that's the shape <c>ImportProfile.HeaderSignature</c>
/// validates — the normalized text itself is never persisted.
/// </summary>
public static class HeaderSignature
{
    /// <summary>
    /// Normalizes every header cell (spec 9.4: minusculas, sin tildes, recortados, espacios
    /// internos simples), joins them with "|", and hashes the result.
    /// </summary>
    public static string Compute(IReadOnlyList<Cell> headerRow)
    {
        var joined = string.Join('|', headerRow.Select(cell => TextNormalization.Normalize(cell.Text)));
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(joined));
        return Convert.ToHexStringLower(hash);
    }
}

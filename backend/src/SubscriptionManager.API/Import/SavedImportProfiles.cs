// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.4's "perfiles recordados": matching a new file's header signature against already-
/// confirmed profiles. Pure — takes the candidate profiles as plain data, so it doesn't need
/// a repository or <c>DbContext</c>; the actual lookup/<c>MarkUsed()</c> call is wired in once
/// the import session and endpoints exist (mini-fase G).
/// </summary>
public static class SavedImportProfiles
{
    /// <summary>"Si un fichero nuevo tiene la misma firma" — an exact match on <see cref="ImportProfile.HeaderSignature"/>.</summary>
    public static ImportProfile? TryFind(string headerSignature, IEnumerable<ImportProfile> profiles) =>
        profiles.FirstOrDefault(profile => profile.HeaderSignature == headerSignature);

    /// <summary>"Se aplica el perfil directamente... confianza alta" — a saved profile is always applied as High confidence, with no re-validation by content.</summary>
    public static ColumnMapping ToColumnMapping(ImportProfile profile) =>
        new(
            profile.DateColumn,
            profile.ConceptColumn,
            profile.AmountColumn,
            profile.DebitColumn,
            profile.CreditColumn,
            profile.SignColumn,
            profile.DateFormat,
            profile.DecimalSeparator,
            ImportConfidence.High);
}

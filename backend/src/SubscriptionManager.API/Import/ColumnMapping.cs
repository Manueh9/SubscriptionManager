// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>Spec 9.4's confidence model. <see cref="Low"/> always implies <c>NeedsConfirmation: true</c> on the <see cref="ColumnMapping"/>.</summary>
public enum ImportConfidence
{
    High,
    Low
}

/// <summary>
/// Spec 9.4's result of assigning columns to roles. Either <see cref="AmountColumn"/> is set,
/// or both <see cref="DebitColumn"/> and <see cref="CreditColumn"/> are — never both, never
/// neither, same shape as <c>ImportProfile</c> enforces.
/// </summary>
public sealed record ColumnMapping(
    int? DateColumn,
    int? ConceptColumn,
    int? AmountColumn,
    int? DebitColumn,
    int? CreditColumn,
    int? SignColumn,
    string? DateFormat,
    char? DecimalSeparator,
    ImportConfidence Confidence)
{
    public bool NeedsConfirmation => Confidence == ImportConfidence.Low;
}

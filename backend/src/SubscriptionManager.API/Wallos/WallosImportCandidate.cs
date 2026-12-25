// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Wallos;

/// <summary>
/// Spec 11.2 (Fase 6, mini-fase C) — one Wallos subscription, fully mapped: ready for the UI's
/// preview-with-warnings (mini-fase D), with every field spec 11.2's "Mapeo" section describes.
/// <see cref="AccentColor"/>/<see cref="Icon"/> are <c>null</c> except on a catalog match — the
/// eventual commit (mini-fase D) just passes them straight into <c>RecurringExpense</c>'s own
/// constructor, which already knows how to default them by <see cref="Kind"/>.
/// </summary>
public sealed record WallosImportCandidate(
    string Name,
    ExpenseKind Kind,
    string? AccentColor,
    string? Icon,
    string? CatalogId,
    int IntervalCount,
    IntervalUnit IntervalUnit,
    decimal Amount,
    DateOnly? AnchorDate,
    ExpenseStatus Status,
    string Description,
    IReadOnlyList<string> Warnings);

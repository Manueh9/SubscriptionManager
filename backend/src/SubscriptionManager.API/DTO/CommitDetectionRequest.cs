// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

/// <summary>
/// Spec 9.8: one accepted detection, with whatever changes the user made (name, kind,
/// amount, interval, active months). Detections are never kept between requests (spec 9.6
/// only runs fresh on every <c>GET .../detections</c>), so the client sends back the full
/// data it already has — there's no <c>detectionId</c> to look anything up by.
/// </summary>
public sealed record CommitDetectionRequest(
    string Name,
    ExpenseKind Kind,
    string AccentColor,
    string Icon,
    int IntervalCount,
    IntervalUnit IntervalUnit,
    AmountMode AmountMode,
    decimal Amount,
    DateOnly AnchorDate,
    int? ActiveMonths,
    string? CatalogId,
    IReadOnlyList<MovementResponse> Movements);

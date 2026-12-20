// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 9.6 step 5's proposal shape, as returned by <c>GET /api/imports/{id}/detections</c> (spec 7.4) — one entry under <c>detections</c> or <c>discarded</c>.</summary>
public sealed record RecurringChargeDetectionResponse(
    string DetectionId,
    string Name,
    ExpenseKind Kind,
    string AccentColor,
    string Icon,
    int IntervalCount,
    IntervalUnit IntervalUnit,
    AmountMode AmountMode,
    decimal Amount,
    DateOnly AnchorDate,
    int? ActiveMonthsSuggestion,
    RecurrenceConfidence Confidence,
    string BankConcept,
    IReadOnlyList<MovementResponse> Movements,
    string? CatalogId);

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 7.4's response for <c>GET /api/imports/{id}/detections</c>: "cobros detectados, descartados y anuales sugeridos".</summary>
public sealed record ImportDetectionsResponse(
    IReadOnlyList<RecurringChargeDetectionResponse> Detections,
    IReadOnlyList<RecurringChargeDetectionResponse> Discarded,
    AnnualSuggestionsResponse AnnualSuggestions);

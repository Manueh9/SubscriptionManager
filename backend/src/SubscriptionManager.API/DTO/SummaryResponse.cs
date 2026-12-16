// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 5.7's dashboard summary, over every expense.</summary>
public record SummaryResponse(
    decimal AnnualTotal,
    decimal MonthlyTotal,
    int ActiveCount,
    int IncompleteCount,
    int TrialCount,
    int InactiveCount,
    Next30DaysResponse Next30Days,
    decimal MonthlyToSetAside,
    IReadOnlyList<KindSummaryResponse> ByKind,
    IReadOnlyList<UpcomingEvent> UpcomingEvents);

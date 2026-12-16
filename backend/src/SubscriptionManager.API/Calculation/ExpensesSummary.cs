// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>Spec 5.7's "what's coming up in the next 30 days" block.</summary>
public sealed record Next30DaysSummary(decimal Total, int Count, DateOnly Until);

/// <summary>One expense's contribution to its <see cref="KindSummary"/> (spec 5.7's two-ring chart).</summary>
public sealed record KindExpenseSummary(int Id, string Name, decimal Annual, decimal Monthly, string AccentColor);

/// <summary>One <see cref="ExpenseKind"/>'s totals and the expenses behind them (spec 5.7).</summary>
public sealed record KindSummary(ExpenseKind Kind, decimal Annual, decimal Monthly, IReadOnlyList<KindExpenseSummary> Expenses);

/// <summary>Spec 5.7's full dashboard summary, across every expense.</summary>
public sealed record ExpensesSummary(
    decimal AnnualTotal,
    decimal MonthlyTotal,
    int ActiveCount,
    int IncompleteCount,
    int TrialCount,
    int InactiveCount,
    Next30DaysSummary Next30Days,
    decimal MonthlyToSetAside,
    IReadOnlyList<KindSummary> ByKind,
    IReadOnlyList<UpcomingEvent> UpcomingEvents);

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

// Same flat shape as RecurringExpenseResponse (spec 7.1 keeps the detail response flat, not
// nested — deliberately duplicated rather than inherited, so this stays easy to read as "the
// one JSON shape a /{id} request returns" without chasing a base type), plus Charges (last
// 24), PriceHistory (all of it) and PriceHistorySeries (spec 5.6's chart series).
public sealed record RecurringExpenseDetailResponse
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required ExpenseKind Kind { get; init; }
    public required ExpenseStatus Status { get; init; }
    public required int IntervalCount { get; init; }
    public required IntervalUnit IntervalUnit { get; init; }
    public required DateOnly? AnchorDate { get; init; }
    public required int? ActiveMonths { get; init; }
    public required DateOnly? StartDate { get; init; }
    public required DateOnly? EndDate { get; init; }
    public required AmountMode AmountMode { get; init; }
    public required decimal? Amount { get; init; }
    public required decimal? AmountMin { get; init; }
    public required decimal? AmountMax { get; init; }
    public required DateOnly? CommitmentEndDate { get; init; }
    public required decimal? EarlyCancellationFee { get; init; }
    public required DateOnly? PromoEndDate { get; init; }
    public required decimal? PriceAfterPromo { get; init; }
    public required DateOnly? TrialEndDate { get; init; }
    public required int? NoticeAmount { get; init; }
    public required NoticeUnit? NoticeUnit { get; init; }
    public required bool RemindBeforeCharge { get; init; }
    public required bool RemindBeforeDeadline { get; init; }
    public required string AccentColor { get; init; }
    public required string Icon { get; init; }
    public required string? CatalogId { get; init; }
    public required bool IsDemo { get; init; }
    public required DateTime CreatedAt { get; init; }
    public required DateTime UpdatedAt { get; init; }
    public required bool IsIncomplete { get; init; }
    public required IReadOnlyList<string> MissingFields { get; init; }

    public required DateOnly? NextChargeDate { get; init; }
    public required DateOnly? PreviousChargeDate { get; init; }
    public required int? DaysUntilNextCharge { get; init; }
    public required int? CycleDays { get; init; }
    public required decimal? CycleProgress { get; init; }
    public required decimal NextChargeAmount { get; init; }
    public required bool IsEstimate { get; init; }
    public required decimal ChargesPerYear { get; init; }
    public required decimal AnnualCost { get; init; }
    public required decimal MonthlyEquivalent { get; init; }
    public required CancellationDeadline? CancellationDeadline { get; init; }
    public required PriceChange? PriceChange { get; init; }
    public required decimal TotalPaid { get; init; }
    public required bool InTrial { get; init; }
    public required IReadOnlyList<UpcomingEvent> UpcomingEvents { get; init; }

    public required IReadOnlyList<ChargeRecordResponse> Charges { get; init; }
    public required IReadOnlyList<PriceHistoryResponse> PriceHistory { get; init; }
    public required IReadOnlyList<PricePoint> PriceHistorySeries { get; init; }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

// The raw fields, plus every calculated field spec 7.1 requires on any expense the API
// returns (nextChargeDate, cycleProgress, cancellationDeadline, priceChange, totalPaid,
// upcomingEvents...). Init-only properties instead of a positional constructor — at ~45
// fields, position-based construction would be unreadable and a prime source of "wrong
// value in the wrong slot" bugs; nothing outside RecurringExpensesController constructs this
// type, so switching away from positional syntax doesn't touch any other file. This is the
// list-item shape; see RecurringExpenseDetailResponse for the single-expense one (adds
// Charges/PriceHistory/PriceHistorySeries).
public sealed record RecurringExpenseResponse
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

    // Calculated fields (spec 7.1). The ring (NextChargeDate.. CycleProgress) is null
    // together, whenever ChargeCycleCalculator itself returns null (Paused/Cancelled/
    // incomplete) — everything else below is never null, because ExpenseCostCalculator,
    // CancellationDeadlineCalculator and friends already resolve those cases to a zero/empty
    // value of their own (spec 5.3, 5.4).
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
}

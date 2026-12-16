// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

// Raw fields only — the calculated ones (nextChargeDate, cycleProgress, cancellationDeadline,
// priceChange, totalPaid, upcomingEvents... spec 7.1) need Phase 2's calendar engine, which
// doesn't exist yet. This is the list-item shape; see RecurringExpenseDetailResponse for the
// single-expense one (adds Charges/PriceHistory).
public record RecurringExpenseResponse(
    int Id,
    string Name,
    string Description,
    ExpenseKind Kind,
    ExpenseStatus Status,
    int IntervalCount,
    IntervalUnit IntervalUnit,
    DateOnly? AnchorDate,
    int? ActiveMonths,
    DateOnly? StartDate,
    DateOnly? EndDate,
    AmountMode AmountMode,
    decimal? Amount,
    decimal? AmountMin,
    decimal? AmountMax,
    DateOnly? CommitmentEndDate,
    decimal? EarlyCancellationFee,
    DateOnly? PromoEndDate,
    decimal? PriceAfterPromo,
    DateOnly? TrialEndDate,
    int? NoticeAmount,
    NoticeUnit? NoticeUnit,
    bool RemindBeforeCharge,
    bool RemindBeforeDeadline,
    string AccentColor,
    string Icon,
    string? CatalogId,
    bool IsDemo,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool IsIncomplete,
    IReadOnlyList<string> MissingFields);

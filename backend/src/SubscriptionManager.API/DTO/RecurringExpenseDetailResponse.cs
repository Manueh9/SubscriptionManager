// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

// Same flat shape as RecurringExpenseResponse (spec 7.1 keeps the detail response flat, not
// nested), plus Charges (last 24) and PriceHistory. priceHistorySeries from the spec example
// is left out for now — it's a charting concern, not needed until there's a chart to feed.
public record RecurringExpenseDetailResponse(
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
    IReadOnlyList<string> MissingFields,
    IReadOnlyList<ChargeRecordResponse> Charges,
    IReadOnlyList<PriceHistoryResponse> PriceHistory);

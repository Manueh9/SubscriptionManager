// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>Spec 5.5's four event kinds.</summary>
public enum UpcomingEventType
{
    CancellationDeadline,
    PromoEnd,
    TrialEnd,
    CommitmentEnd
}

/// <summary>
/// One row of spec 5.5's "what's coming up soon" list. A single flat shape (instead of one
/// record per Type) because the fields genuinely overlap in spirit — expenseId/expenseName/
/// Kind/AccentColor/Type/Date/DaysLeft are common to all four — only the last few fields
/// are type-specific, and each is null except for the Type that uses it:
/// CancellationDeadline -> RenewalDate/NoticeAmount/NoticeUnit; PromoEnd ->
/// CurrentChargeAmount/PriceAfterPromo; TrialEnd -> FirstChargeAfterTrialAmount;
/// CommitmentEnd -> EarlyCancellationFee.
/// </summary>
public sealed record UpcomingEvent(
    int ExpenseId,
    string ExpenseName,
    ExpenseKind Kind,
    string AccentColor,
    UpcomingEventType Type,
    DateOnly Date,
    int DaysLeft,
    DateOnly? RenewalDate = null,
    int? NoticeAmount = null,
    NoticeUnit? NoticeUnit = null,
    decimal? CurrentChargeAmount = null,
    decimal? PriceAfterPromo = null,
    decimal? FirstChargeAfterTrialAmount = null,
    decimal? EarlyCancellationFee = null);

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Backup;

/// <summary>
/// Spec 11.1's own JSON backup format. Deliberately not reusing any of the API's existing
/// response DTOs (<c>RecurringExpenseResponse</c> and friends): those carry Phase 2's
/// calculated fields (nextChargeDate, cycleProgress...), which are derived from "today" and
/// have no business being frozen into a point-in-time backup — a backup restored a year later
/// should recompute them fresh, not resurrect stale ones. This is the raw, persisted shape
/// only: every column <see cref="Domain.Entities.RecurringExpense"/> and friends actually store.
/// </summary>
public sealed record BackupDocument(
    string Format,
    int Version,
    DateTime ExportedAt,
    BackupSettings Settings,
    IReadOnlyList<BackupExpense> Expenses,
    IReadOnlyList<BackupImportProfile> ImportProfiles);

/// <summary>Spec 4.7's <c>AppSettings</c> singleton row — minus its own <c>Id</c>, which is meaningless (there's only ever one).</summary>
public sealed record BackupSettings(
    int? PaydayDay,
    int PaymentsPerYear,
    int ExtraPayMonths,
    int ReminderDaysBefore,
    int ReminderHour,
    bool IsDemo);

/// <summary>
/// Every <c>RecurringExpense</c> column, plus its own <see cref="Charges"/>/<see cref="PriceHistory"/>
/// nested right underneath — spec 11.1's own example shape. <see cref="Id"/> travels along for
/// reference (so the JSON itself stays legible/diffable against the live database), but
/// restoring (mini-fase B) doesn't try to reproduce it: a restore gives every row a fresh id,
/// same as any other "create" in this app. Nothing today keeps an id alive across a restore
/// (the ICS calendar is generated on demand, not subscribed to), so there's no correctness
/// reason to fight EF Core's normal id generation for this.
/// </summary>
public sealed record BackupExpense(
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
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<BackupCharge> Charges,
    IReadOnlyList<BackupPriceHistory> PriceHistory);

/// <summary>One <c>ChargeRecord</c>. <c>RecurringExpenseId</c>/<c>IsDemo</c> are left out: the first is redundant once nested under its own expense, the second would always be <c>false</c> here (demo charges never make it into the backup at all).</summary>
public sealed record BackupCharge(
    int Id,
    DateOnly Date,
    decimal Amount,
    ChargeSource Source,
    string? BankConcept,
    string? DedupKey,
    DateTime CreatedAt);

/// <summary>One <c>PriceHistory</c> entry. Same reasoning as <see cref="BackupCharge"/> for leaving out <c>RecurringExpenseId</c>.</summary>
public sealed record BackupPriceHistory(int Id, decimal OldPrice, decimal NewPrice, DateTime ChangedAt);

/// <summary>One saved <c>ImportProfile</c> (spec 9.3's remembered column mapping) — these are never demo data, so every one of them is always exported.</summary>
public sealed record BackupImportProfile(
    int Id,
    string HeaderSignature,
    int DateColumn,
    int ConceptColumn,
    int? AmountColumn,
    int? DebitColumn,
    int? CreditColumn,
    int? SignColumn,
    string? DateFormat,
    char? DecimalSeparator,
    DateTime CreatedAt,
    DateTime LastUsedAt);

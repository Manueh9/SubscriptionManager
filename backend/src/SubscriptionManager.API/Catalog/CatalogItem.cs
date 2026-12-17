// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Catalog;

/// <summary>
/// One entry of the embedded catalog (spec 10.1, 10.2) — a known Spanish service with the
/// defaults a new RecurringExpense should start with. Read-only reference data, never
/// persisted: <see cref="RecurringExpense.CatalogId"/> stores only this record's <see cref="Id"/>.
/// </summary>
/// <param name="Verified">
/// Spec 10.3 — whether <see cref="BankPatterns"/> has been checked against a real,
/// publicly documented source (bank statements, the provider's own billing descriptor...).
/// Defaults to true: the spec only calls out specific items as still provisional, so an
/// item missing this field in the JSON is one of the already-confirmed ones.
/// </param>
public sealed record CatalogItem(
    string Id,
    string Name,
    IReadOnlyList<string> Aliases,
    ExpenseKind Kind,
    int IntervalCount,
    IntervalUnit IntervalUnit,
    AmountMode AmountMode,
    int? ActiveMonths,
    CatalogNotice? Notice,
    bool SuggestIfMissing,
    string AccentColor,
    string Icon,
    IReadOnlyList<string> BankPatterns,
    bool Verified = true);

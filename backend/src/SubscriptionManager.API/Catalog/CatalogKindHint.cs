// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Catalog;

/// <summary>
/// Spec 10.1 — a pattern that identifies an expense's <see cref="Kind"/> but not the exact
/// service (e.g. an insurer's name alone doesn't say whether it's the home or the car
/// policy). Not consumed anywhere yet: matching bank concepts against these (and against
/// CatalogItem.BankPatterns) is the importer's job, spec 9.6, Phase 4.
/// </summary>
public sealed record CatalogKindHint(
    ExpenseKind Kind, int IntervalCount, IntervalUnit IntervalUnit, CatalogNotice? Notice, string Icon, IReadOnlyList<string> BankPatterns);

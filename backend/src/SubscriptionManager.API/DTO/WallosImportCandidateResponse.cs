// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 11.2 — one mapped Wallos subscription, with its warnings, as <c>POST /api/import/wallos/preview</c> (Fase 6, mini-fase D) returns it.</summary>
public sealed record WallosImportCandidateResponse(
    string Name,
    ExpenseKind Kind,
    string? AccentColor,
    string? Icon,
    string? CatalogId,
    int IntervalCount,
    IntervalUnit IntervalUnit,
    decimal Amount,
    DateOnly? AnchorDate,
    ExpenseStatus Status,
    string Description,
    IReadOnlyList<string> Warnings);

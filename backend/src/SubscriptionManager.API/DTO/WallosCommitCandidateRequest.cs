// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.ComponentModel.DataAnnotations;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

/// <summary>
/// Spec 11.2's "recibe la lista del paso anterior, quiza editada por el usuario" — the same
/// fields <see cref="WallosImportCandidateResponse"/> carries, minus <c>Warnings</c>: those are
/// preview-only information, nothing a commit request needs to send back.
/// </summary>
public sealed record WallosCommitCandidateRequest(
    string Name,
    [EnumDataType(typeof(ExpenseKind), ErrorMessage = "El tipo de gasto indicado no es válido.")] ExpenseKind Kind,
    string? AccentColor,
    string? Icon,
    string? CatalogId,
    int IntervalCount,
    [EnumDataType(typeof(IntervalUnit), ErrorMessage = "La unidad de intervalo indicada no es válida.")] IntervalUnit IntervalUnit,
    decimal Amount,
    DateOnly? AnchorDate,
    [EnumDataType(typeof(ExpenseStatus), ErrorMessage = "El estado indicado no es válido.")] ExpenseStatus Status,
    string Description);

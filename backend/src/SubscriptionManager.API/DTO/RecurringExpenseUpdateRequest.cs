// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.ComponentModel.DataAnnotations;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

// No AmountMode/AmountMin/AmountMax here — RecurringExpense has no method yet to change
// those (only ChangeAmount, for a Fixed expense's Amount). Amount is included so the
// controller can detect a real change and route it through ChangeAmount (PriceHistory),
// the same split UpdateDetails itself enforces.
public record RecurringExpenseUpdateRequest(
    string Name,
    [EnumDataType(typeof(ExpenseKind), ErrorMessage = "El tipo de gasto indicado no es válido.")] ExpenseKind Kind,
    string Description,
    int IntervalCount,
    [EnumDataType(typeof(IntervalUnit), ErrorMessage = "La unidad de intervalo indicada no es válida.")] IntervalUnit IntervalUnit,
    DateOnly? AnchorDate,
    int? ActiveMonths,
    DateOnly? StartDate,
    DateOnly? EndDate,
    decimal? Amount,
    DateOnly? CommitmentEndDate,
    decimal? EarlyCancellationFee,
    DateOnly? PromoEndDate,
    decimal? PriceAfterPromo,
    DateOnly? TrialEndDate,
    int? NoticeAmount,
    [EnumDataType(typeof(NoticeUnit), ErrorMessage = "La unidad de preaviso indicada no es válida.")] NoticeUnit? NoticeUnit,
    bool RemindBeforeCharge,
    bool RemindBeforeDeadline,
    string AccentColor,
    string Icon,
    string? CatalogId);

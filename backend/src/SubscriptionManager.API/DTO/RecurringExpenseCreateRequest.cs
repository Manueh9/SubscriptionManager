// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.ComponentModel.DataAnnotations;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

public record RecurringExpenseCreateRequest(
    string Name,
    [EnumDataType(typeof(ExpenseKind), ErrorMessage = "El tipo de gasto indicado no es válido.")] ExpenseKind Kind,
    string Description = "",
    int IntervalCount = 1,
    [EnumDataType(typeof(IntervalUnit), ErrorMessage = "La unidad de intervalo indicada no es válida.")] IntervalUnit IntervalUnit = IntervalUnit.Month,
    DateOnly? AnchorDate = null,
    int? ActiveMonths = null,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    [EnumDataType(typeof(AmountMode), ErrorMessage = "El modo de importe indicado no es válido.")] AmountMode AmountMode = AmountMode.Fixed,
    decimal? Amount = null,
    decimal? AmountMin = null,
    decimal? AmountMax = null,
    DateOnly? CommitmentEndDate = null,
    decimal? EarlyCancellationFee = null,
    DateOnly? PromoEndDate = null,
    decimal? PriceAfterPromo = null,
    DateOnly? TrialEndDate = null,
    int? NoticeAmount = null,
    [EnumDataType(typeof(NoticeUnit), ErrorMessage = "La unidad de preaviso indicada no es válida.")] NoticeUnit? NoticeUnit = null,
    bool RemindBeforeDeadline = true,
    string? AccentColor = null,
    string? Icon = null,
    string? CatalogId = null);

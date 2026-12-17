// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.ComponentModel.DataAnnotations;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

// Name/Kind/IntervalCount/IntervalUnit/AmountMode are nullable — not because they're
// optional in general, but so CatalogId (spec 10.4) can tell "the client didn't send this"
// apart from "the client explicitly chose the same value the catalog would have defaulted
// to". The controller falls back to catalogId's item, then to the same literal defaults
// these had before (Subscription/1/Month/Fixed), so behavior without a catalogId is
// unchanged — see RecurringExpensesController.NewExpenseFrom.
public record RecurringExpenseCreateRequest(
    string? Name = null,
    [EnumDataType(typeof(ExpenseKind), ErrorMessage = "El tipo de gasto indicado no es válido.")] ExpenseKind? Kind = null,
    string Description = "",
    int? IntervalCount = null,
    [EnumDataType(typeof(IntervalUnit), ErrorMessage = "La unidad de intervalo indicada no es válida.")] IntervalUnit? IntervalUnit = null,
    DateOnly? AnchorDate = null,
    int? ActiveMonths = null,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    [EnumDataType(typeof(AmountMode), ErrorMessage = "El modo de importe indicado no es válido.")] AmountMode? AmountMode = null,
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

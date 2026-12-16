// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.ComponentModel.DataAnnotations;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

public record ChangeExpenseStatusRequest(
    [EnumDataType(typeof(ExpenseStatus), ErrorMessage = "El estado indicado no es válido.")] ExpenseStatus Status);

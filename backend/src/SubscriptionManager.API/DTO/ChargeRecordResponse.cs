// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

public record ChargeRecordResponse(
    int Id,
    int RecurringExpenseId,
    DateOnly Date,
    decimal Amount,
    ChargeSource Source,
    string? BankConcept,
    bool IsDemo,
    DateTime CreatedAt);

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

public record ForecastChargeResponse(DateOnly Date, int ExpenseId, string Name, ExpenseKind Kind, decimal Amount, bool IsEstimate, string AccentColor);

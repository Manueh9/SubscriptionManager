// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

public record ForecastMonthResponse(int Year, int Month, DateOnly From, DateOnly To, bool IsPartial, decimal Total, int Count, bool IsMostExpensive);

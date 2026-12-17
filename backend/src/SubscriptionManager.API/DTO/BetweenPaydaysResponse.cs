// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

public record BetweenPaydaysResponse(DateOnly From, DateOnly To, decimal Total, int Count, bool IncludesExtraPay);

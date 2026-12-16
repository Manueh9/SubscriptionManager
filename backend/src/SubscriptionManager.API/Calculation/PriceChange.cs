// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Calculation;

/// <summary>Spec 5.6 — the most recent meaningful price change for a Fixed expense.</summary>
public sealed record PriceChange(decimal From, decimal To, decimal Percent, DateOnly FromDate, DateOnly ToDate);

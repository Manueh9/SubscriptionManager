// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// The estimated amount of a single charge on a given date (spec 5.2). <see cref="IsEstimate"/>
/// is true for Variable/Approximate expenses — the frontend puts a "≈" in front of those.
/// </summary>
public sealed record EstimatedCharge(decimal Amount, bool IsEstimate);

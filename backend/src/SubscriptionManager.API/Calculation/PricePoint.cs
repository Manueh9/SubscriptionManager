// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Calculation;

/// <summary>One point of spec 5.6's detail-screen price chart.</summary>
public sealed record PricePoint(DateOnly Date, decimal Amount);

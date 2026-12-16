// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Calculation;

/// <summary>Spec 5.6's result: the price-change badge, total paid to date, and the chart series.</summary>
public sealed record ExpensePriceInfo(PriceChange? PriceChange, decimal TotalPaid, IReadOnlyList<PricePoint> PriceHistorySeries);

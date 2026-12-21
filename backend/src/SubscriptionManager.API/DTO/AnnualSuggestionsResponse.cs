// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 9.7's suggested annual catalog items, plus the covered period the UI needs to phrase its explanatory text ("con seis meses de movimientos..."). <see cref="Items"/> reuses <see cref="CatalogItem"/> directly — same as <c>GET /api/catalog</c>, it's already the right shape.</summary>
public sealed record AnnualSuggestionsResponse(int CoveredMonths, IReadOnlyList<CatalogItem> Items);

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Catalog;

/// <summary>The shape of the whole embedded catalog.es.json resource (spec 10.1).</summary>
public sealed record CatalogDocument(int Version, IReadOnlyList<CatalogItem> Items, IReadOnlyList<CatalogKindHint> KindHints);

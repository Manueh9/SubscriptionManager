// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Catalog;

/// <summary>Spec 10.1 — the "usual notice period" a catalog item suggests (only insurance items have one).</summary>
public sealed record CatalogNotice(int Amount, NoticeUnit Unit);

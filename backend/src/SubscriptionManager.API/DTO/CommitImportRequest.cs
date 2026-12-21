// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>
/// Spec 9.8's request body for <c>POST /api/imports/{id}/commit</c>. <see cref="AcceptedAnnualCatalogIds"/>
/// (mini-fase H3) defaults to <c>null</c>, not an empty array, purely so existing single-argument
/// callers (every test written before H3) keep compiling — <c>Commit</c> treats a <c>null</c> list
/// exactly like an empty one.
/// </summary>
public sealed record CommitImportRequest(IReadOnlyList<CommitDetectionRequest> Detections, IReadOnlyList<string>? AcceptedAnnualCatalogIds = null);

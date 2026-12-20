// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 9.8's request body for <c>POST /api/imports/{id}/commit</c>.</summary>
public sealed record CommitImportRequest(IReadOnlyList<CommitDetectionRequest> Detections);

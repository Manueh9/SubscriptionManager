// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 11.2's response for <c>POST /api/import/wallos/preview</c> — "vista previa con avisos por elemento".</summary>
public sealed record WallosPreviewResponse(IReadOnlyList<WallosImportCandidateResponse> Candidates);

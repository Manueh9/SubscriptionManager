// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 11.2's request body for <c>POST /api/import/wallos/commit</c> — only the candidates the user actually chose to import.</summary>
public sealed record WallosCommitRequest(IReadOnlyList<WallosCommitCandidateRequest> Candidates);

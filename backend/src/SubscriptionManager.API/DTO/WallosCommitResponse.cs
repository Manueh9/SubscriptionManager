// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 11.2's response for <c>POST /api/import/wallos/commit</c> — the ids of the expenses just created.</summary>
public sealed record WallosCommitResponse(IReadOnlyList<int> CreatedExpenseIds);

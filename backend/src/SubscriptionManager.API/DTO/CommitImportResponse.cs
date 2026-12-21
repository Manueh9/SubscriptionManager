// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 9.8: "devuelve los ids creados y actualizados", plus any <see cref="PriceChangeCandidates"/> the user should be asked about.</summary>
public sealed record CommitImportResponse(
    IReadOnlyList<int> CreatedExpenseIds,
    IReadOnlyList<int> UpdatedExpenseIds,
    IReadOnlyList<PriceChangeCandidateResponse> PriceChangeCandidates);

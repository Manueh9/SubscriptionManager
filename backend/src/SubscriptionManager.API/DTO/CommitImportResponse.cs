// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 9.8: "devuelve los ids creados y actualizados." <see cref="UpdatedExpenseIds"/> stays empty until mini-fase H2 adds the merge-with-an-existing-expense path.</summary>
public sealed record CommitImportResponse(IReadOnlyList<int> CreatedExpenseIds, IReadOnlyList<int> UpdatedExpenseIds);

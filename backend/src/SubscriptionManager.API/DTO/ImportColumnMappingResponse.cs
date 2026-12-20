// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 7.4's <c>mapping</c> object — just the column indices; the confidence/format/separator parts of <c>ColumnMapping</c> surface as their own top-level fields on <see cref="ImportedFileResponse"/>.</summary>
public sealed record ImportColumnMappingResponse(
    int? DateColumn,
    int? ConceptColumn,
    int? AmountColumn,
    int? DebitColumn,
    int? CreditColumn,
    int? SignColumn);

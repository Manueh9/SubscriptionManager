// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>The column indices the user picked by hand — spec 7.4's <c>PUT .../mapping</c>. No confidence/format/separator fields: those are derived server-side from the file's content, same as automatic detection.</summary>
public sealed record ImportColumnMappingRequest(
    int? DateColumn,
    int? ConceptColumn,
    int? AmountColumn,
    int? DebitColumn,
    int? CreditColumn,
    int? SignColumn);

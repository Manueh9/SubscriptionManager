// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 7.4's response shape for <c>POST /api/imports</c> and <c>POST /api/imports/{id}/files</c>.</summary>
public sealed record ImportSessionResponse(string ImportId, IReadOnlyList<ImportedFileResponse> Files);

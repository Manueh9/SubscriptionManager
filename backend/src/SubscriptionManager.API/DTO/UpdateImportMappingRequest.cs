// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 7.4: "corrige la asignacion de columnas o la hoja" — either, or both, in the same request.</summary>
public sealed record UpdateImportMappingRequest(string? SheetName, ImportColumnMappingRequest? Mapping);

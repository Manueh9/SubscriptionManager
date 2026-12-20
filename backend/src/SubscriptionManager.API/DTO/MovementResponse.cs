// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 7.4's <c>sampleRows</c> shape — matches <c>Import.Movement</c> field for field, but DTOs never expose domain/engine types directly over the wire.</summary>
public sealed record MovementResponse(DateOnly Date, string Concept, decimal Amount);

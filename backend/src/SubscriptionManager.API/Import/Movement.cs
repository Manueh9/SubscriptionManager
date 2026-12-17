// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>Spec 9.1's internal movement shape: <see cref="Amount"/> is negative for charges, positive for payments.</summary>
public sealed record Movement(DateOnly Date, string Concept, decimal Amount);

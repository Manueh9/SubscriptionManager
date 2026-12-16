// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Calculation;

/// <summary>Spec 5.4's result: when to cancel to make the next real renewal, and which one.</summary>
public sealed record CancellationDeadline(DateOnly Date, int DaysLeft, DateOnly RenewalDate);

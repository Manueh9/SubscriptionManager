// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// The charge immediately before and after "today", for the card's day ring (spec 5.1).
/// </summary>
public sealed record ChargeCycle(
    DateOnly PreviousChargeDate,
    DateOnly NextChargeDate,
    int DaysUntilNextCharge,
    int CycleDays,
    decimal CycleProgress);

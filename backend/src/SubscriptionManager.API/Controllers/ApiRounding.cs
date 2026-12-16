// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;

namespace SubscriptionManager.API.Controllers;

/// <summary>
/// The one place amounts get rounded to 2 decimals (MidpointRounding.AwayFromZero) before
/// leaving the API — Calculation/ itself never rounds, by design, so every controller that
/// returns a calculated amount goes through here. Shared between RecurringExpensesController
/// and SummaryController, both of which embed UpcomingEvent records.
/// </summary>
internal static class ApiRounding
{
    public static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static decimal? Round2(decimal? value) => value is { } v ? Round2(v) : null;

    // UpcomingEvent carries a handful of estimated/stored amounts of its own
    // (CurrentChargeAmount, PriceAfterPromo, FirstChargeAfterTrialAmount,
    // EarlyCancellationFee) that need the same rounding as everything else — easy to miss
    // since the record gets embedded wholesale into a response instead of being unpacked
    // field by field like ExpenseCost/ExpensePriceInfo are.
    public static UpcomingEvent Round(UpcomingEvent upcomingEvent) => upcomingEvent with
    {
        CurrentChargeAmount = Round2(upcomingEvent.CurrentChargeAmount),
        PriceAfterPromo = Round2(upcomingEvent.PriceAfterPromo),
        FirstChargeAfterTrialAmount = Round2(upcomingEvent.FirstChargeAfterTrialAmount),
        EarlyCancellationFee = Round2(upcomingEvent.EarlyCancellationFee),
    };
}

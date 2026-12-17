// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 5.8/5.9's forecast. Paydays/BeforeNextPayday/BetweenPaydays are null together when there's no PaydayDay set.</summary>
public record ForecastResponse(
    IReadOnlyList<ForecastChargeResponse> Charges,
    IReadOnlyList<ForecastMonthResponse> Months,
    IReadOnlyList<PaydayResponse>? Paydays,
    BeforeNextPaydayResponse? BeforeNextPayday,
    BetweenPaydaysResponse? BetweenPaydays,
    HuchaResponse Hucha);

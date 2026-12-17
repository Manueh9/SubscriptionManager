// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>One predicted charge within the forecast window (spec 5.8).</summary>
public sealed record ForecastCharge(
    DateOnly Date, int ExpenseId, string Name, ExpenseKind Kind, decimal Amount, bool IsEstimate, string AccentColor);

/// <summary>One calendar month touching the forecast window (spec 5.8).</summary>
public sealed record ForecastMonth(
    int Year, int Month, DateOnly From, DateOnly To, bool IsPartial, decimal Total, int Count, bool IsMostExpensive);

/// <summary>One payday within the window (spec 5.8).</summary>
public sealed record Payday(DateOnly Date, bool IsExtraPay);

/// <summary>Charges between today and the next payday (spec 5.8).</summary>
public sealed record BeforeNextPayday(DateOnly Until, decimal Total, int Count);

/// <summary>Charges between the next payday and the one after it (spec 5.8).</summary>
public sealed record BetweenPaydays(DateOnly From, DateOnly To, decimal Total, int Count, bool IncludesExtraPay);

/// <summary>One expense's contribution to the savings bucket (spec 5.9).</summary>
public sealed record HuchaItem(int ExpenseId, string Name, DateOnly NextDate, decimal NextAmount, decimal MonthlyShare, decimal ShouldHaveSaved);

/// <summary>Spec 5.9's "deberías llevar apartados" savings bucket.</summary>
public sealed record Hucha(decimal MonthlyAmount, IReadOnlyList<HuchaItem> Items);

/// <summary>Spec 5.8/5.9's full forecast. Paydays/BeforeNextPayday/BetweenPaydays are null together when AppSettings.PaydayDay is null.</summary>
public sealed record Forecast(
    IReadOnlyList<ForecastCharge> Charges,
    IReadOnlyList<ForecastMonth> Months,
    IReadOnlyList<Payday>? Paydays,
    BeforeNextPayday? BeforeNextPayday,
    BetweenPaydays? BetweenPaydays,
    Hucha Hucha);

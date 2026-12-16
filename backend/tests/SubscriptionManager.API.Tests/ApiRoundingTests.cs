// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Controllers;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="ApiRounding"/>.</summary>
public class ApiRoundingTests
{
    [Theory]
    [InlineData(10.005, 10.01)] // away from zero on a midpoint
    [InlineData(10.004, 10.00)]
    [InlineData(-10.005, -10.01)]
    public void Round2_RoundsToTwoDecimals_AwayFromZero(decimal value, decimal expected) =>
        Assert.Equal(expected, ApiRounding.Round2(value));

    [Fact]
    public void Round_RoundsEveryAmountField_OnAnUpcomingEvent()
    {
        var upcomingEvent = new UpcomingEvent(
            1, "Netflix", ExpenseKind.Subscription, "#111111", UpcomingEventType.PromoEnd, new DateOnly(2026, 6, 15), 10,
            CurrentChargeAmount: 10.005m, PriceAfterPromo: 20.005m, FirstChargeAfterTrialAmount: 30.005m, EarlyCancellationFee: 40.005m);

        var rounded = ApiRounding.Round(upcomingEvent);

        Assert.Equal(10.01m, rounded.CurrentChargeAmount);
        Assert.Equal(20.01m, rounded.PriceAfterPromo);
        Assert.Equal(30.01m, rounded.FirstChargeAfterTrialAmount);
        Assert.Equal(40.01m, rounded.EarlyCancellationFee);
    }

    [Fact]
    public void Round_LeavesAbsentAmountFieldsAsNull()
    {
        var upcomingEvent = new UpcomingEvent(
            1, "Netflix", ExpenseKind.Subscription, "#111111", UpcomingEventType.CommitmentEnd, new DateOnly(2026, 6, 15), 10);

        var rounded = ApiRounding.Round(upcomingEvent);

        Assert.Null(rounded.CurrentChargeAmount);
        Assert.Null(rounded.PriceAfterPromo);
        Assert.Null(rounded.FirstChargeAfterTrialAmount);
        Assert.Null(rounded.EarlyCancellationFee);
    }
}

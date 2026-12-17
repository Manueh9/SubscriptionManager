// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests of <see cref="ForecastCalculator"/> (spec 5.8, 5.9). Every expense is
/// Fixed-amount, for the same reason as <see cref="ExpensesSummaryCalculatorTests"/> — a
/// RecurringExpense built outside EF Core always has Id == 0, so several in the same list
/// sharing real ChargeRecords would collide; Fixed mode never needs them.
/// </summary>
public class ForecastCalculatorTests
{
    private static readonly ILookup<int, ChargeRecord> NoCharges = Array.Empty<ChargeRecord>().ToLookup(c => c.RecurringExpenseId);
    private static readonly AppSettings NoPayday = new();

    private static RecurringExpense NewExpense(
        DateOnly anchorDate, IntervalUnit intervalUnit = IntervalUnit.Month, int intervalCount = 1, decimal amount = 10m,
        DateOnly? endDate = null, DateOnly? startDate = null, DateOnly? trialEndDate = null) =>
        new(
            $"Expense-{Guid.NewGuid()}", ExpenseKind.Subscription, anchorDate: anchorDate, intervalUnit: intervalUnit,
            intervalCount: intervalCount, amount: amount, endDate: endDate, startDate: startDate, trialEndDate: trialEndDate);

    [Fact]
    public void Calculate_GeneratesCharges_WithinTheWindow_Inclusive()
    {
        var today = new DateOnly(2026, 6, 15);
        var expense = NewExpense(today, intervalUnit: IntervalUnit.Day, intervalCount: 30, amount: 25m);

        var forecast = ForecastCalculator.Calculate([expense], today, days: 30, NoCharges, NoPayday);

        Assert.Equal(2, forecast.Charges.Count); // today, and today+30 (exactly on the boundary)
        Assert.All(forecast.Charges, charge => Assert.Equal(25m, charge.Amount));
        Assert.Equal(expense.Name, forecast.Charges[0].Name);
        Assert.Equal(ExpenseKind.Subscription, forecast.Charges[0].Kind);
    }

    [Fact]
    public void Calculate_ExcludesPausedExpenses_FromCharges()
    {
        var today = new DateOnly(2026, 6, 15);
        var expense = NewExpense(today);
        expense.ChangeStatus(ExpenseStatus.Paused);

        var forecast = ForecastCalculator.Calculate([expense], today, days: 90, NoCharges, NoPayday);

        Assert.Empty(forecast.Charges);
    }

    [Fact]
    public void Calculate_Months_ClipsPartialMonthsToTheWindow()
    {
        var today = new DateOnly(2026, 6, 15);
        var expense = NewExpense(today);

        var forecast = ForecastCalculator.Calculate([expense], today, days: 30, NoCharges, NoPayday); // horizon = 2026-07-15

        Assert.Equal(2, forecast.Months.Count);

        var june = forecast.Months[0];
        Assert.Equal((2026, 6), (june.Year, june.Month));
        Assert.True(june.IsPartial);
        Assert.Equal(today, june.From);
        Assert.Equal(new DateOnly(2026, 6, 30), june.To);

        var july = forecast.Months[1];
        Assert.True(july.IsPartial);
        Assert.Equal(new DateOnly(2026, 7, 1), july.From);
        Assert.Equal(new DateOnly(2026, 7, 15), july.To);
    }

    [Fact]
    public void Calculate_Months_MarksTheHighestTotalAsMostExpensive_FirstOnATie()
    {
        var today = new DateOnly(2026, 1, 1);
        var expense = NewExpense(today, intervalUnit: IntervalUnit.Month, amount: 10m); // 10 every month, forever -> every month ties at 10

        var forecast = ForecastCalculator.Calculate([expense], today, days: 65, NoCharges, NoPayday); // touches Jan, Feb, Mar

        var mostExpensive = forecast.Months.Where(m => m.IsMostExpensive).ToList();
        var winner = Assert.Single(mostExpensive);
        Assert.Equal(1, winner.Month); // January — the first on a tie
    }

    [Fact]
    public void Calculate_Payroll_IsNull_WhenPaydayDayIsNull()
    {
        var today = new DateOnly(2026, 6, 15);

        var forecast = ForecastCalculator.Calculate([], today, days: 90, NoCharges, NoPayday);

        Assert.Null(forecast.Paydays);
        Assert.Null(forecast.BeforeNextPayday);
        Assert.Null(forecast.BetweenPaydays);
    }

    [Fact]
    public void Calculate_Payroll_ClampsPaydayDayToTheLastDayOfAShortMonth()
    {
        var today = new DateOnly(2026, 1, 1);
        var settings = new AppSettings(paydayDay: 31);

        var forecast = ForecastCalculator.Calculate([], today, days: 60, NoCharges, settings); // touches Jan, Feb, part of Mar

        Assert.NotNull(forecast.Paydays);
        Assert.Equal([new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28)], forecast.Paydays.Select(p => p.Date));
    }

    [Fact]
    public void Calculate_Payroll_FlagsExtraPayMonths()
    {
        var today = new DateOnly(2026, 5, 15);
        var settings = new AppSettings(paydayDay: 1, paymentsPerYear: 14); // defaults extra-pay months to June + December

        var forecast = ForecastCalculator.Calculate([], today, days: 60, NoCharges, settings); // touches June, July

        Assert.NotNull(forecast.Paydays);
        var june = forecast.Paydays.Single(p => p.Date.Month == 6);
        var july = forecast.Paydays.Single(p => p.Date.Month == 7);
        Assert.True(june.IsExtraPay);
        Assert.False(july.IsExtraPay);
    }

    [Fact]
    public void Calculate_NextPayday_SkipsToNextMonth_WhenTodayIsItselfAPayday()
    {
        var today = new DateOnly(2026, 1, 31);
        var settings = new AppSettings(paydayDay: 31);

        var forecast = ForecastCalculator.Calculate([], today, days: 90, NoCharges, settings);

        Assert.Equal(new DateOnly(2026, 2, 28), forecast.BeforeNextPayday!.Until);
    }

    [Fact]
    public void Calculate_BeforeAndBetweenPaydays_LookBeyondTheForecastWindow_WhenNeeded()
    {
        // A tiny 5-day window, but the next payday (and the one after it) are both well
        // beyond it — spec 5.8 doesn't say these are bounded by `days`, and they shouldn't be:
        // it's a real calendar fact, independent of how far ahead the caller chose to look.
        var today = new DateOnly(2026, 1, 1);
        var expense = NewExpense(new DateOnly(2026, 1, 20), amount: 50m); // charges the 20th of every month
        var settings = new AppSettings(paydayDay: 25);

        var forecast = ForecastCalculator.Calculate([expense], today, days: 5, NoCharges, settings);

        Assert.Equal(new DateOnly(2026, 1, 25), forecast.BeforeNextPayday!.Until);
        Assert.Equal(50m, forecast.BeforeNextPayday.Total); // the 20th falls before the 25th
        Assert.Equal(new DateOnly(2026, 1, 25), forecast.BetweenPaydays!.From);
        Assert.Equal(new DateOnly(2026, 2, 25), forecast.BetweenPaydays.To);
        Assert.Equal(50m, forecast.BetweenPaydays.Total); // Feb 20th falls inside [Jan25, Feb25)
    }

    [Fact]
    public void Calculate_Hucha_OnlyIncludesExpensesWithChargesPerYearOfSixOrFewer()
    {
        var today = new DateOnly(2026, 6, 15);
        var monthly = NewExpense(today, intervalUnit: IntervalUnit.Month); // 12/year -> excluded
        var bimonthly = NewExpense(today, intervalUnit: IntervalUnit.Month, intervalCount: 2); // 6/year -> included

        var forecast = ForecastCalculator.Calculate([monthly, bimonthly], today, days: 90, NoCharges, NoPayday);

        var item = Assert.Single(forecast.Hucha.Items);
        Assert.Equal(bimonthly.Name, item.Name);
    }

    [Fact]
    public void Calculate_Hucha_ComputesShouldHaveSaved_PerTheSpecFormula()
    {
        // Bimonthly, anchored Jan 1: charges Jan1, Mar1, May1, Jul1... Today = Apr1, exactly
        // between Mar1 (previous) and May1 (next) — 31 days since Mar1, 61 days total.
        var today = new DateOnly(2026, 4, 1);
        var expense = NewExpense(new DateOnly(2026, 1, 1), intervalUnit: IntervalUnit.Month, intervalCount: 2, amount: 100m);

        var forecast = ForecastCalculator.Calculate([expense], today, days: 90, NoCharges, NoPayday);

        var item = Assert.Single(forecast.Hucha.Items);
        Assert.Equal(new DateOnly(2026, 3, 1), today.AddDays(-31)); // sanity-check the date math below
        Assert.Equal(new DateOnly(2026, 5, 1), item.NextDate);
        Assert.Equal(100m, item.NextAmount);
        Assert.Equal(100m * 31m / 61m, item.ShouldHaveSaved);
        Assert.Equal(forecast.Hucha.MonthlyAmount, item.MonthlyShare);
    }

    [Fact]
    public void Calculate_Hucha_ShouldHaveSavedIsZero_WhenThereIsNoPreviousChargeYet()
    {
        var today = new DateOnly(2026, 6, 15);
        var expense = NewExpense(
            new DateOnly(2026, 1, 1), intervalUnit: IntervalUnit.Month, intervalCount: 2, amount: 100m,
            startDate: today.AddMonths(1)); // hasn't started yet as of today

        var forecast = ForecastCalculator.Calculate([expense], today, days: 90, NoCharges, NoPayday);

        var item = Assert.Single(forecast.Hucha.Items);
        Assert.Equal(0m, item.ShouldHaveSaved);
    }

    [Fact]
    public void Calculate_Hucha_ExcludesAnExpenseWithNoUpcomingCharge()
    {
        var today = new DateOnly(2026, 6, 15);
        var expense = NewExpense(
            new DateOnly(2026, 1, 1), intervalUnit: IntervalUnit.Month, intervalCount: 2, amount: 100m,
            endDate: today.AddMonths(-1)); // already stopped charging

        var forecast = ForecastCalculator.Calculate([expense], today, days: 90, NoCharges, NoPayday);

        Assert.Empty(forecast.Hucha.Items);
    }
}

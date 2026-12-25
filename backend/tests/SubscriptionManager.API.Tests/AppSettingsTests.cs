// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests of <see cref="AppSettings"/> — no HTTP server, no database.
/// </summary>
public class AppSettingsTests
{
    [Fact]
    public void Constructor_SetsExpectedDefaults()
    {
        var settings = new AppSettings();

        Assert.Null(settings.PaydayDay);
        Assert.Equal(12, settings.PaymentsPerYear);
        Assert.Equal(7, settings.ReminderDaysBefore);
        Assert.Equal(9, settings.ReminderHour);
        Assert.False(settings.IsDemo);
    }

    [Fact]
    public void Constructor_DefaultsExtraPayMonths_ToJuneAndDecember()
    {
        const int june = 1 << 5;
        const int december = 1 << 11;

        var settings = new AppSettings();

        Assert.Equal(june | december, settings.ExtraPayMonths);
    }

    [Fact]
    public void UpdateSettings_UpdatesFields_ButNotIsDemo()
    {
        var settings = new AppSettings(isDemo: true);

        settings.UpdateSettings(paydayDay: 25, paymentsPerYear: 12, extraPayMonths: 0, reminderDaysBefore: 3, reminderHour: 20);

        Assert.Equal(25, settings.PaydayDay);
        Assert.Equal(3, settings.ReminderDaysBefore);
        Assert.Equal(20, settings.ReminderHour);
        Assert.True(settings.IsDemo);
    }

    [Fact]
    public void EnableDemo_SetsPayrollToTheSpecsExactValues_AndTheFlag()
    {
        var settings = new AppSettings(paydayDay: 1, paymentsPerYear: 12, reminderDaysBefore: 3, reminderHour: 20);

        settings.EnableDemo();

        Assert.Equal(28, settings.PaydayDay);
        Assert.Equal(14, settings.PaymentsPerYear);
        Assert.Equal((1 << 5) | (1 << 11), settings.ExtraPayMonths); // June + December
        Assert.True(settings.IsDemo);
    }

    [Fact]
    public void EnableDemo_LeavesTheReminderSettingsUntouched()
    {
        var settings = new AppSettings(reminderDaysBefore: 3, reminderHour: 20);

        settings.EnableDemo();

        Assert.Equal(3, settings.ReminderDaysBefore);
        Assert.Equal(20, settings.ReminderHour);
    }

    [Fact]
    public void DisableDemo_ResetsEveryFieldToTheConstructorsOwnDefaults()
    {
        var settings = new AppSettings(paydayDay: 28, paymentsPerYear: 14, reminderDaysBefore: 1, reminderHour: 0, isDemo: true);

        settings.DisableDemo();

        Assert.Null(settings.PaydayDay);
        Assert.Equal(12, settings.PaymentsPerYear);
        Assert.Equal((1 << 5) | (1 << 11), settings.ExtraPayMonths);
        Assert.Equal(7, settings.ReminderDaysBefore);
        Assert.Equal(9, settings.ReminderHour);
        Assert.False(settings.IsDemo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    public void Constructor_Throws_WhenPaydayDayIsOutOfRange(int paydayDay) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new AppSettings(paydayDay: paydayDay));

    [Fact]
    public void Constructor_Throws_WhenPaymentsPerYearIsNeither12Nor14() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new AppSettings(paymentsPerYear: 13));

    [Fact]
    public void Constructor_Throws_WhenFourteenPaymentsHasExtraPayMonthsWithoutExactlyTwoMonths() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new AppSettings(paymentsPerYear: 14, extraPayMonths: 1 << 5));

    [Fact]
    public void Constructor_AllowsFourteenPayments_WithExactlyTwoExtraPayMonths()
    {
        var settings = new AppSettings(paymentsPerYear: 14, extraPayMonths: (1 << 5) | (1 << 11));

        Assert.Equal(14, settings.PaymentsPerYear);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void Constructor_Throws_WhenReminderDaysBeforeIsOutOfRange(int reminderDaysBefore) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new AppSettings(reminderDaysBefore: reminderDaysBefore));

    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    public void Constructor_Throws_WhenReminderHourIsOutOfRange(int reminderHour) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new AppSettings(reminderHour: reminderHour));
}

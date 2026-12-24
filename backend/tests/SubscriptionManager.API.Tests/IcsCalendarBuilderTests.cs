// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calendar;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="IcsCalendarBuilder"/> (spec 11.3, Fase 5 mini-fase C).</summary>
public class IcsCalendarBuilderTests
{
    private static readonly DateOnly Today = new(2027, 1, 10);
    private static readonly DateTimeOffset GeneratedAt = new(2027, 1, 10, 10, 30, 0, TimeSpan.Zero);

    private static ILookup<int, ChargeRecord> NoCharges() => Array.Empty<ChargeRecord>().ToLookup(charge => charge.RecurringExpenseId);

    private static string Build(IReadOnlyList<RecurringExpense> expenses, int reminderDaysBefore = 7, int reminderHour = 9) =>
        IcsCalendarBuilder.Build(expenses, NoCharges(), Today, reminderDaysBefore, reminderHour, GeneratedAt);

    [Fact]
    public void Build_StartsWithTheExactHeaderLines()
    {
        var lines = Build([]).Split("\r\n");

        Assert.Equal("BEGIN:VCALENDAR", lines[0]);
        Assert.Equal("VERSION:2.0", lines[1]);
        Assert.Equal("PRODID:-//Subscription Manager//ES", lines[2]);
        Assert.Equal("CALSCALE:GREGORIAN", lines[3]);
        Assert.Equal("METHOD:PUBLISH", lines[4]);
        Assert.Equal("X-WR-CALNAME:Subscription Manager", lines[5]);
    }

    [Fact]
    public void Build_EndsWithEndVcalendar_FollowedByATrailingCrLf()
    {
        Assert.EndsWith("END:VCALENDAR\r\n", Build([]));
    }

    [Fact]
    public void Build_WithNoExpenses_HasOnlyTheHeaderAndTheFooter()
    {
        var result = Build([]);

        Assert.DoesNotContain("BEGIN:VEVENT", result);
        Assert.DoesNotContain("END:VEVENT", result);
    }

    [Fact]
    public void Build_IncludesAChargeEvent_ForAnActiveExpense()
    {
        var expense = new RecurringExpense("Netflix", ExpenseKind.Subscription, anchorDate: new DateOnly(2027, 1, 15), amount: 14.99m);

        var result = Build([expense]);

        Assert.Contains("BEGIN:VEVENT", result);
        Assert.Contains("SUMMARY:Cobro: Netflix", result);
    }

    [Fact]
    public void Build_IncludesChargesUpTo12MonthsAhead_NotJustTheOld90DayHorizon()
    {
        // Monthly from the 15th: the last occurrence on/before Today+12 months (2028-01-10) is
        // 2027-12-15 (339 days out, well past the 90-day horizon UpcomingEventCalculator alone
        // would use) — 2028-01-15, the next one, falls outside the window and must be excluded.
        var expense = new RecurringExpense("Netflix", ExpenseKind.Subscription, anchorDate: new DateOnly(2027, 1, 15), amount: 14.99m);

        var result = Build([expense]);

        Assert.Contains("DTSTART;VALUE=DATE:20271215", result);
        Assert.DoesNotContain("DTSTART;VALUE=DATE:20280115", result);
    }

    [Fact]
    public void Build_IncludesUpcomingEvents_PastTheOld90DayHorizon_WithinTheNew12MonthWindow()
    {
        // 2027-09-01 is ~234 days from Today — past the Calculation layer's own default 90-day
        // horizon, but well inside the calendar's 12-month window.
        var expense = new RecurringExpense(
            "Fibra y móvil", ExpenseKind.Subscription, anchorDate: new DateOnly(2026, 1, 1), amount: 30m,
            commitmentEndDate: new DateOnly(2027, 9, 1));

        var result = Build([expense]);

        Assert.Contains("SUMMARY:Fin de la permanencia: Fibra y móvil", result);
    }

    [Fact]
    public void Build_WithASingleExpenseList_OnlyIncludesThatExpensesEvents()
    {
        var netflix = new RecurringExpense("Netflix", ExpenseKind.Subscription, anchorDate: new DateOnly(2027, 1, 15), amount: 14.99m);
        var spotify = new RecurringExpense("Spotify", ExpenseKind.Subscription, anchorDate: new DateOnly(2027, 1, 20), amount: 9.99m);

        var result = IcsCalendarBuilder.Build([netflix], NoCharges(), Today, 7, 9, GeneratedAt);

        Assert.Contains("Netflix", result);
        Assert.DoesNotContain("Spotify", result);

        // Same expenses, both given this time — proves one method serves both endpoints.
        var both = IcsCalendarBuilder.Build([netflix, spotify], NoCharges(), Today, 7, 9, GeneratedAt);

        Assert.Contains("Netflix", both);
        Assert.Contains("Spotify", both);
    }

    [Fact]
    public void Build_ThreadsTheReminderSettings_IntoChargeAlarms()
    {
        var expense = new RecurringExpense("Seguro de hogar", ExpenseKind.Insurance, intervalUnit: IntervalUnit.Year, anchorDate: new DateOnly(2027, 1, 15), amount: 120m);

        // Spec 11.3's own worked example: 7 days' notice at 9:00 -> TRIGGER:-P6DT15H.
        Assert.Contains("TRIGGER:-P6DT15H", Build([expense], reminderDaysBefore: 7, reminderHour: 9));
    }

    [Fact]
    public void Build_FoldsLongLines()
    {
        var expense = new RecurringExpense(new string('x', 100), ExpenseKind.Subscription, anchorDate: new DateOnly(2027, 1, 15), amount: 14.99m);

        Assert.Contains("\r\n ", Build([expense]));
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Calendar;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>Pure unit tests of <see cref="IcsEventBuilder"/> (spec 11.3, Fase 5 mini-fase B).</summary>
public class IcsEventBuilderTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2027, 1, 10, 10, 30, 0, TimeSpan.Zero);

    // Monthly: 12 charges/year, so RemindBeforeCharge is false. Yearly: 1/year, so true.
    private static RecurringExpense MonthlyExpense(string name = "Netflix", decimal amount = 14.99m) => new(
        name, ExpenseKind.Subscription, anchorDate: new DateOnly(2027, 1, 15), amount: amount);

    private static RecurringExpense YearlyExpense(string name = "Seguro de hogar", decimal amount = 120m) => new(
        name, ExpenseKind.Insurance, intervalUnit: IntervalUnit.Year, anchorDate: new DateOnly(2027, 1, 15), amount: amount);

    [Fact]
    public void BuildCharge_ProducesTheExactSummaryLine_ForAFixedAmount()
    {
        var expense = MonthlyExpense();
        var lines = IcsEventBuilder.BuildCharge(expense, new DateOnly(2027, 1, 15), new EstimatedCharge(14.99m, IsEstimate: false), 7, 9, GeneratedAt);

        // "," is one of RFC 5545's significant characters, so it comes out escaped as "\,"
        // (spec 11.3 — IcsFormatting.Escape runs on every SUMMARY/DESCRIPTION text).
        Assert.Contains("SUMMARY:Cobro: Netflix · 14\\,99 €", lines);
    }

    [Fact]
    public void BuildCharge_PutsTheEstimateMarkerBeforeTheAmount_WhenTheChargeIsAnEstimate()
    {
        var expense = MonthlyExpense();
        var lines = IcsEventBuilder.BuildCharge(expense, new DateOnly(2027, 1, 15), new EstimatedCharge(14.99m, IsEstimate: true), 7, 9, GeneratedAt);

        Assert.Contains("SUMMARY:Cobro: Netflix · ≈14\\,99 €", lines);
    }

    [Fact]
    public void BuildCharge_FormatsAWholeAmount_WithTwoDecimals()
    {
        var expense = MonthlyExpense(amount: 12m);
        var lines = IcsEventBuilder.BuildCharge(expense, new DateOnly(2027, 1, 15), new EstimatedCharge(12m, IsEstimate: false), 7, 9, GeneratedAt);

        Assert.Contains("SUMMARY:Cobro: Netflix · 12\\,00 €", lines);
    }

    [Fact]
    public void BuildCharge_SetsADayLongEvent_StartingOnTheChargeDate()
    {
        var expense = MonthlyExpense();
        var lines = IcsEventBuilder.BuildCharge(expense, new DateOnly(2027, 1, 15), new EstimatedCharge(14.99m, IsEstimate: false), 7, 9, GeneratedAt);

        Assert.Contains("DTSTART;VALUE=DATE:20270115", lines);
        Assert.Contains("DTEND;VALUE=DATE:20270116", lines);
    }

    [Fact]
    public void BuildCharge_UsesTheStableUidScheme()
    {
        var expense = MonthlyExpense();
        var lines = IcsEventBuilder.BuildCharge(expense, new DateOnly(2027, 1, 15), new EstimatedCharge(14.99m, IsEstimate: false), 7, 9, GeneratedAt);

        Assert.Contains($"UID:{expense.Id}-charge-20270115@subscription-manager", lines);
    }

    [Fact]
    public void BuildCharge_SetsDTSTAMP_InUtcIcsFormat()
    {
        var expense = MonthlyExpense();
        var lines = IcsEventBuilder.BuildCharge(expense, new DateOnly(2027, 1, 15), new EstimatedCharge(14.99m, IsEstimate: false), 7, 9, GeneratedAt);

        Assert.Contains("DTSTAMP:20270110T103000Z", lines);
    }

    [Fact]
    public void BuildCharge_HasNoAlarm_WhenTheExpenseDoesNotRemindBeforeCharge()
    {
        var expense = MonthlyExpense(); // 12 charges/year -> RemindBeforeCharge is false
        var lines = IcsEventBuilder.BuildCharge(expense, new DateOnly(2027, 1, 15), new EstimatedCharge(14.99m, IsEstimate: false), 7, 9, GeneratedAt);

        Assert.False(expense.RemindBeforeCharge);
        Assert.DoesNotContain("BEGIN:VALARM", lines);
    }

    [Fact]
    public void BuildCharge_HasAnAlarm_WithTheSpecsExactTriggerExample_WhenTheExpenseRemindsBeforeCharge()
    {
        var expense = YearlyExpense(); // 1 charge/year -> RemindBeforeCharge is true
        var lines = IcsEventBuilder.BuildCharge(expense, new DateOnly(2027, 1, 15), new EstimatedCharge(120m, IsEstimate: false), reminderDaysBefore: 7, reminderHour: 9, GeneratedAt);

        Assert.True(expense.RemindBeforeCharge);
        Assert.Contains("BEGIN:VALARM", lines);
        Assert.Contains("ACTION:DISPLAY", lines);
        // Spec 11.3's own worked example: 9:00, 7 days before -> TRIGGER:-P6DT15H.
        Assert.Contains("TRIGGER:-P6DT15H", lines);
        Assert.Contains("END:VALARM", lines);
    }

    [Theory]
    [InlineData(1, 0, "-P1D")]
    [InlineData(1, 23, "-PT1H")]
    [InlineData(30, 0, "-P30D")]
    public void BuildCharge_ComputesTheTriggerRelativeToMidnightOfTheEventDay(int reminderDaysBefore, int reminderHour, string expectedTrigger)
    {
        var expense = YearlyExpense();
        var lines = IcsEventBuilder.BuildCharge(expense, new DateOnly(2027, 1, 15), new EstimatedCharge(120m, IsEstimate: false), reminderDaysBefore, reminderHour, GeneratedAt);

        Assert.Contains($"TRIGGER:{expectedTrigger}", lines);
    }

    [Fact]
    public void BuildCharge_LinesAreBetweenBeginAndEndVevent()
    {
        var expense = MonthlyExpense();
        var lines = IcsEventBuilder.BuildCharge(expense, new DateOnly(2027, 1, 15), new EstimatedCharge(14.99m, IsEstimate: false), 7, 9, GeneratedAt);

        Assert.Equal("BEGIN:VEVENT", lines[0]);
        Assert.Equal("END:VEVENT", lines[^1]);
    }

    [Fact]
    public void BuildUpcomingEvent_CancellationDeadline_HasTheExactSummaryAndDescription()
    {
        var upcomingEvent = new UpcomingEvent(
            42, "Seguro de hogar", ExpenseKind.Insurance, "#000000",
            UpcomingEventType.CancellationDeadline, new DateOnly(2026, 12, 15), 25,
            RenewalDate: new DateOnly(2027, 1, 15));

        var lines = IcsEventBuilder.BuildUpcomingEvent(upcomingEvent, remindBeforeDeadline: true, 7, 9, GeneratedAt);

        Assert.Contains("SUMMARY:Fecha límite de baja: Seguro de hogar", lines);
        // The comma after "renovar" is escaped too, same as the charge amount's.
        Assert.Contains("DESCRIPTION:Si no quieres renovar\\, avisa antes de esta fecha. Renovación: 15/01/2027.", lines);
        Assert.Contains("UID:42-deadline-20261215@subscription-manager", lines);
    }

    [Theory]
    [InlineData(UpcomingEventType.PromoEnd, "promo-end", "Fin de la promoción: Fibra y móvil")]
    [InlineData(UpcomingEventType.TrialEnd, "trial-end", "Fin de la prueba gratuita: Fibra y móvil")]
    [InlineData(UpcomingEventType.CommitmentEnd, "commitment-end", "Fin de la permanencia: Fibra y móvil")]
    public void BuildUpcomingEvent_OtherKinds_HaveTheExactSummaryAndNoDescription(UpcomingEventType type, string expectedSlug, string expectedSummary)
    {
        var upcomingEvent = new UpcomingEvent(7, "Fibra y móvil", ExpenseKind.Subscription, "#000000", type, new DateOnly(2027, 2, 1), 10);

        var lines = IcsEventBuilder.BuildUpcomingEvent(upcomingEvent, remindBeforeDeadline: false, 7, 9, GeneratedAt);

        Assert.Contains($"SUMMARY:{expectedSummary}", lines);
        Assert.Contains($"UID:7-{expectedSlug}-20270201@subscription-manager", lines);
        Assert.DoesNotContain(lines, line => line.StartsWith("DESCRIPTION:"));
    }

    [Fact]
    public void BuildUpcomingEvent_HasNoAlarm_WhenRemindBeforeDeadlineIsFalse()
    {
        var upcomingEvent = new UpcomingEvent(1, "Fibra y móvil", ExpenseKind.Subscription, "#000000", UpcomingEventType.PromoEnd, new DateOnly(2027, 2, 1), 10);

        var lines = IcsEventBuilder.BuildUpcomingEvent(upcomingEvent, remindBeforeDeadline: false, 7, 9, GeneratedAt);

        Assert.DoesNotContain("BEGIN:VALARM", lines);
    }

    [Fact]
    public void BuildUpcomingEvent_HasAnAlarm_WhenRemindBeforeDeadlineIsTrue()
    {
        var upcomingEvent = new UpcomingEvent(1, "Fibra y móvil", ExpenseKind.Subscription, "#000000", UpcomingEventType.PromoEnd, new DateOnly(2027, 2, 1), 10);

        var lines = IcsEventBuilder.BuildUpcomingEvent(upcomingEvent, remindBeforeDeadline: true, 7, 9, GeneratedAt);

        Assert.Contains("BEGIN:VALARM", lines);
    }
}

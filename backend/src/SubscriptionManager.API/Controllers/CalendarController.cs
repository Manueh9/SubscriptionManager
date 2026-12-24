// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.Calendar;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Controllers;

/// <summary>Spec 11.3, 7.4 — the full .ics calendar: every expense, next 12 months. The one-expense version (spec table's other row) lives on <see cref="RecurringExpensesController.GetCalendar"/> instead, right next to the rest of that resource's endpoints.</summary>
[ApiController]
[Route("api")]
public class CalendarController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider) : ControllerBase
{
    /// <returns>A downloadable .ics file with every expense's charges, deadlines, and promo/trial/commitment ends for the next 12 months.</returns>
    [HttpGet("calendar.ics")]
    public async Task<ActionResult> Get()
    {
        var expenses = await dbContext.RecurringExpenses.AsNoTracking().ToListAsync();
        var expenseIds = expenses.Select(expense => expense.Id).ToList();

        var chargesByExpense = (await dbContext.ChargeRecords.AsNoTracking()
            .Where(charge => expenseIds.Contains(charge.RecurringExpenseId))
            .ToListAsync())
            .ToLookup(charge => charge.RecurringExpenseId);

        var settings = await dbContext.AppSettings.AsNoTracking().FirstOrDefaultAsync() ?? new AppSettings();
        var now = timeProvider.GetUtcNow();

        var ics = IcsCalendarBuilder.Build(expenses, chargesByExpense, DateOnly.FromDateTime(now.UtcDateTime), settings.ReminderDaysBefore, settings.ReminderHour, now);

        return File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", "subscription-manager.ics");
    }
}

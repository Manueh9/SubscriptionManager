// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Controllers;

/// <summary>The dashboard summary (spec 5.7, 7.2).</summary>
[ApiController]
[Route("api/summary")]
public class SummaryController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider) : ControllerBase
{
    /// <returns>200 with the summary.</returns>
    [HttpGet]
    public async Task<ActionResult<SummaryResponse>> Get()
    {
        var expenses = await dbContext.RecurringExpenses.AsNoTracking().ToListAsync();
        var expenseIds = expenses.Select(expense => expense.Id).ToList();

        var chargesByExpense = (await dbContext.ChargeRecords.AsNoTracking()
            .Where(charge => expenseIds.Contains(charge.RecurringExpenseId))
            .ToListAsync())
            .ToLookup(charge => charge.RecurringExpenseId);

        var summary = ExpensesSummaryCalculator.Calculate(expenses, DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime), chargesByExpense);

        return Ok(ToResponse(summary));
    }

    private static SummaryResponse ToResponse(ExpensesSummary summary) => new(
        ApiRounding.Round2(summary.AnnualTotal),
        ApiRounding.Round2(summary.MonthlyTotal),
        summary.ActiveCount,
        summary.IncompleteCount,
        summary.TrialCount,
        summary.InactiveCount,
        new Next30DaysResponse(ApiRounding.Round2(summary.Next30Days.Total), summary.Next30Days.Count, summary.Next30Days.Until),
        ApiRounding.Round2(summary.MonthlyToSetAside),
        summary.ByKind.Select(ToResponse).ToList(),
        summary.UpcomingEvents.Select(ApiRounding.Round).ToList());

    private static KindSummaryResponse ToResponse(KindSummary kind) => new(
        kind.Kind,
        ApiRounding.Round2(kind.Annual),
        ApiRounding.Round2(kind.Monthly),
        kind.Expenses.Select(expense => new KindExpenseResponse(
            expense.Id, expense.Name, ApiRounding.Round2(expense.Annual), ApiRounding.Round2(expense.Monthly), expense.AccentColor))
            .ToList());
}

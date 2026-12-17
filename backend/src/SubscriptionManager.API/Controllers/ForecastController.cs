// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Controllers;

/// <summary>The charge/payday forecast and savings bucket (spec 5.8, 5.9, 7.2).</summary>
[ApiController]
[Route("api/forecast")]
public class ForecastController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider) : ControllerBase
{
    /// <param name="days">Window length in days, 1-365. Defaults to 90.</param>
    /// <returns>200 with the forecast, or 400 if <paramref name="days"/> is out of range.</returns>
    [HttpGet]
    public async Task<ActionResult<ForecastResponse>> Get([FromQuery] int days = 90)
    {
        if (days is < 1 or > 365)
        {
            return BadRequest("El número de días debe estar entre 1 y 365.");
        }

        var expenses = await dbContext.RecurringExpenses.AsNoTracking().ToListAsync();
        var expenseIds = expenses.Select(expense => expense.Id).ToList();

        var chargesByExpense = (await dbContext.ChargeRecords.AsNoTracking()
            .Where(charge => expenseIds.Contains(charge.RecurringExpenseId))
            .ToListAsync())
            .ToLookup(charge => charge.RecurringExpenseId);

        // Unlike SettingsController, a GET here has no business creating the settings row if
        // it's missing — an in-memory default (never saved) is all this read-only forecast needs.
        var settings = await dbContext.AppSettings.AsNoTracking().FirstOrDefaultAsync() ?? new AppSettings();

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var forecast = ForecastCalculator.Calculate(expenses, today, days, chargesByExpense, settings);

        return Ok(ToResponse(forecast));
    }

    private static ForecastResponse ToResponse(Forecast forecast) => new(
        forecast.Charges.Select(charge => new ForecastChargeResponse(
            charge.Date, charge.ExpenseId, charge.Name, charge.Kind, ApiRounding.Round2(charge.Amount), charge.IsEstimate, charge.AccentColor))
            .ToList(),
        forecast.Months.Select(month => new ForecastMonthResponse(
            month.Year, month.Month, month.From, month.To, month.IsPartial, ApiRounding.Round2(month.Total), month.Count, month.IsMostExpensive))
            .ToList(),
        forecast.Paydays?.Select(payday => new PaydayResponse(payday.Date, payday.IsExtraPay)).ToList(),
        forecast.BeforeNextPayday is { } before ? new BeforeNextPaydayResponse(before.Until, ApiRounding.Round2(before.Total), before.Count) : null,
        forecast.BetweenPaydays is { } between
            ? new BetweenPaydaysResponse(between.From, between.To, ApiRounding.Round2(between.Total), between.Count, between.IncludesExtraPay)
            : null,
        new HuchaResponse(
            ApiRounding.Round2(forecast.Hucha.MonthlyAmount),
            forecast.Hucha.Items.Select(item => new HuchaItemResponse(
                item.ExpenseId, item.Name, item.NextDate, ApiRounding.Round2(item.NextAmount), ApiRounding.Round2(item.MonthlyShare), ApiRounding.Round2(item.ShouldHaveSaved)))
                .ToList()));
}

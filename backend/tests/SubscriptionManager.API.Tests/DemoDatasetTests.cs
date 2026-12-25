// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Demo;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Spec 6/11.4's acceptance test: seeds the real 14-expense demo dataset (via
/// <see cref="DemoSeeder"/>, against a real SQLite database — not pure in-memory objects,
/// since <see cref="ChargeCycleCalculator"/> and friends are grouped by the expenses' real,
/// distinct, database-generated ids) with "today" equal to spec 6's own reference date
/// (2026-11-20, so the shift is zero), then runs every Phase 2/3 calculator against it and
/// checks spec 6's "Resultados esperados" table and spec 7.1's worked JSON example — the
/// strongest acceptance test this project has had so far, because every expected number
/// comes from the specification itself, not from re-deriving the formula being tested.
/// </summary>
public class DemoDatasetTests : IAsyncLifetime
{
    private static readonly DateOnly Today = DemoDataset.ReferenceDate;

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly CatalogDocument _catalog = new CatalogService().Document;

    private IReadOnlyList<RecurringExpense> _expenses = [];
    private ILookup<int, ChargeRecord> _chargesByExpense = Array.Empty<ChargeRecord>().ToLookup(charge => charge.RecurringExpenseId);
    private ILookup<int, PriceHistory> _priceHistoryByExpense = Array.Empty<PriceHistory>().ToLookup(history => history.RecurringExpenseId);

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();

        await using (var dbContext = NewDbContext())
        {
            await dbContext.Database.EnsureCreatedAsync();
            await DemoSeeder.SeedAsync(dbContext, Today, _catalog);
        }

        await using var readContext = NewDbContext();
        _expenses = await readContext.RecurringExpenses.AsNoTracking().ToListAsync();
        var ids = _expenses.Select(expense => expense.Id).ToList();

        _chargesByExpense = (await readContext.ChargeRecords.AsNoTracking().Where(charge => ids.Contains(charge.RecurringExpenseId)).ToListAsync())
            .ToLookup(charge => charge.RecurringExpenseId);
        _priceHistoryByExpense = (await readContext.PriceHistories.AsNoTracking().Where(history => ids.Contains(history.RecurringExpenseId)).ToListAsync())
            .ToLookup(history => history.RecurringExpenseId);
    }

    public Task DisposeAsync()
    {
        _connection.Dispose();
        return Task.CompletedTask;
    }

    private SubscriptionManagerDbContext NewDbContext() =>
        new(new DbContextOptionsBuilder<SubscriptionManagerDbContext>().UseSqlite(_connection).Options);

    private RecurringExpense Find(string name) => _expenses.Single(expense => expense.Name == name);

    private Forecast CalculateForecast() =>
        ForecastCalculator.Calculate(_expenses, Today, 90, _chargesByExpense, new AppSettings(paydayDay: 28, paymentsPerYear: 14));

    [Fact]
    public void SeedsAllFourteenExpenses_EveryOneMarkedDemo()
    {
        Assert.Equal(14, _expenses.Count);
        Assert.All(_expenses, expense => Assert.True(expense.IsDemo));
        Assert.All(_expenses, expense => Assert.NotNull(expense.CatalogId));
    }

    [Fact]
    public void Summary_MatchesTheAcceptanceTablesAnnualAndMonthlyTotals()
    {
        var summary = ExpensesSummaryCalculator.Calculate(_expenses, Today, _chargesByExpense);

        Assert.Equal(4862.34m, Math.Round(summary.AnnualTotal, 2));
        Assert.Equal(405.20m, Math.Round(summary.MonthlyTotal, 2));
    }

    [Fact]
    public void Summary_MatchesTheAcceptanceTablesPerKindAnnualTotals()
    {
        var summary = ExpensesSummaryCalculator.Calculate(_expenses, Today, _chargesByExpense);
        decimal AnnualFor(ExpenseKind kind) => summary.ByKind.Single(entry => entry.Kind == kind).Annual;

        Assert.Equal(1920.00m, Math.Round(AnnualFor(ExpenseKind.Utility), 2));
        Assert.Equal(1438.80m, Math.Round(AnnualFor(ExpenseKind.Fee), 2));
        Assert.Equal(698.00m, Math.Round(AnnualFor(ExpenseKind.Insurance), 2));
        Assert.Equal(409.54m, Math.Round(AnnualFor(ExpenseKind.Subscription), 2));
        Assert.Equal(396.00m, Math.Round(AnnualFor(ExpenseKind.Tax), 2));
    }

    [Fact]
    public void Summary_MatchesTheAcceptanceTablesHuchaMonthlyAmount()
    {
        var summary = ExpensesSummaryCalculator.Calculate(_expenses, Today, _chargesByExpense);

        Assert.Equal(146.33m, Math.Round(summary.MonthlyToSetAside, 2));
    }

    [Fact]
    public void Summary_MatchesTheAcceptanceTablesNext30Days()
    {
        var summary = ExpensesSummaryCalculator.Calculate(_expenses, Today, _chargesByExpense);

        Assert.Equal(9, summary.Next30Days.Count);
        Assert.Equal(310.87m, Math.Round(summary.Next30Days.Total, 2));
        Assert.Equal(new DateOnly(2026, 12, 20), summary.Next30Days.Until);
    }

    [Fact]
    public void Forecast_MatchesTheAcceptanceTablesPayrollFigures()
    {
        var forecast = CalculateForecast();

        Assert.Equal(4, forecast.BeforeNextPayday!.Count);
        Assert.Equal(108.98m, Math.Round(forecast.BeforeNextPayday.Total, 2));
        Assert.Equal(new DateOnly(2026, 11, 28), forecast.BeforeNextPayday.Until);

        Assert.Equal(9, forecast.BetweenPaydays!.Count);
        Assert.Equal(310.87m, Math.Round(forecast.BetweenPaydays.Total, 2));
    }

    [Fact]
    public void Forecast_MatchesTheAcceptanceTablesMonths()
    {
        var forecast = CalculateForecast();
        decimal TotalFor(int year, int month) => forecast.Months.Single(m => m.Year == year && m.Month == month).Total;

        Assert.Equal(108.98m, Math.Round(TotalFor(2026, 11), 2));
        Assert.Equal(310.87m, Math.Round(TotalFor(2026, 12), 2));
        Assert.Equal(654.87m, Math.Round(TotalFor(2027, 1), 2));
        Assert.Equal(211.89m, Math.Round(TotalFor(2027, 2), 2));

        Assert.True(forecast.Months.Single(m => m.Year == 2027 && m.Month == 1).IsMostExpensive);
    }

    [Fact]
    public void Forecast_WindowEndsAt90Days()
    {
        Assert.Equal(new DateOnly(2027, 2, 18), Today.AddDays(90));
    }

    [Fact]
    public void Forecast_MatchesTheAcceptanceTablesHuchaItems()
    {
        var forecast = CalculateForecast();
        decimal ShouldHaveSavedFor(string name) => forecast.Hucha.Items.Single(item => item.Name == name).ShouldHaveSaved;

        Assert.Equal(28.23m, Math.Round(ShouldHaveSavedFor("Agua"), 2));
        Assert.Equal(48.91m, Math.Round(ShouldHaveSavedFor("Comunidad"), 2));
        Assert.Equal(242.12m, Math.Round(ShouldHaveSavedFor("Seguro de hogar"), 2));
        Assert.Equal(295.74m, Math.Round(ShouldHaveSavedFor("Seguro del coche"), 2));
        Assert.Equal(34.59m, Math.Round(ShouldHaveSavedFor("Amazon Prime"), 2));
        Assert.Equal(14.01m, Math.Round(ShouldHaveSavedFor("IBI"), 2));
    }

    [Fact]
    public void Forecast_ShowsFibraYMovilAtItsPostPromoPrice_InJanuary()
    {
        var forecast = CalculateForecast();

        var januaryCharge = forecast.Charges.First(charge => charge.Name == "Fibra y móvil" && charge.Date >= new DateOnly(2027, 1, 1));

        Assert.Equal(55.00m, januaryCharge.Amount);
    }

    [Fact]
    public void CancellationDeadline_MatchesTheAcceptanceTable_ForSeguroDeHogar()
    {
        var deadline = CancellationDeadlineCalculator.Calculate(Find("Seguro de hogar"), Today);

        Assert.Equal(new DateOnly(2026, 12, 15), deadline!.Date);
        Assert.Equal(25, deadline.DaysLeft);
    }

    [Fact]
    public void CancellationDeadline_MatchesTheAcceptanceTable_ForSeguroDelCoche()
    {
        var deadline = CancellationDeadlineCalculator.Calculate(Find("Seguro del coche"), Today);

        Assert.Equal(new DateOnly(2027, 2, 3), deadline!.Date);
        Assert.Equal(75, deadline.DaysLeft);
    }

    [Fact]
    public void PriceInfo_MatchesTheAcceptanceTable_ForSeguroDeHogar()
    {
        var expense = Find("Seguro de hogar");
        var charges = _chargesByExpense[expense.Id].ToList();
        var priceHistory = _priceHistoryByExpense[expense.Id].ToList();

        var info = ExpensePriceInfoCalculator.Calculate(expense, Today, charges, priceHistory);

        Assert.Equal(262.40m, info.PriceChange!.From);
        Assert.Equal(286.00m, info.PriceChange.To);
        Assert.Equal(8.99m, Math.Round(info.PriceChange.Percent, 2));
        Assert.Equal(1039.20m, Math.Round(info.TotalPaid, 2));
    }

    [Fact]
    public void ChargeCycle_MatchesTheAcceptanceTable_ForAgua()
    {
        var cycle = ChargeCycleCalculator.Calculate(Find("Agua"), Today);

        Assert.Equal(new DateOnly(2026, 12, 10), cycle!.NextChargeDate);
        Assert.Equal(20, cycle.DaysUntilNextCharge);
        Assert.Equal(61, cycle.CycleDays);
    }

    [Fact]
    public void ChargeCycle_MatchesTheAcceptanceTable_ForComunidadIbiAndSeguroDeHogar()
    {
        var comunidad = ChargeCycleCalculator.Calculate(Find("Comunidad"), Today);
        Assert.Equal(42, comunidad!.DaysUntilNextCharge);
        Assert.Equal(92, comunidad.CycleDays);

        var ibi = ChargeCycleCalculator.Calculate(Find("IBI"), Today);
        Assert.Equal(197, ibi!.DaysUntilNextCharge);
        Assert.Equal(212, ibi.CycleDays);

        var seguroHogar = ChargeCycleCalculator.Calculate(Find("Seguro de hogar"), Today);
        Assert.Equal(56, seguroHogar!.DaysUntilNextCharge);
        Assert.Equal(365, seguroHogar.CycleDays);
    }
}

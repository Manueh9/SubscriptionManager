// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

// A fresh WebApiFactory per test, like SettingsEndpointsTests/SummaryEndpointsTests — the
// forecast aggregates every expense plus the single AppSettings row.
public class ForecastEndpointsTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly WebApiFactory _factory = new();
    private readonly HttpClient _client;

    public ForecastEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Get_Returns200_WithAnEmptyForecast_WhenThereAreNoExpenses()
    {
        var response = await _client.GetAsync("/api/forecast");
        var body = await response.Content.ReadFromJsonAsync<ForecastResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Empty(body.Charges);
        Assert.Empty(body.Hucha.Items);
        Assert.Null(body.Paydays); // no AppSettings row yet -> PaydayDay defaults to null
    }

    [Theory]
    [InlineData(0)]
    [InlineData(366)]
    public async Task Get_Returns400_WhenDaysIsOutOfRange(int days)
    {
        var response = await _client.GetAsync($"/api/forecast?days={days}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_IncludesACreatedExpense_InTheCharges()
    {
        var request = new RecurringExpenseCreateRequest(
            "Netflix", ExpenseKind.Subscription, AnchorDate: WebApiFactory.Today, Amount: 10m);
        await _client.PostAsJsonAsync("/api/expenses", request);

        var body = await _client.GetFromJsonAsync<ForecastResponse>("/api/forecast?days=20", JsonOptions); // short enough to exclude next month's occurrence

        Assert.NotNull(body);
        var charge = Assert.Single(body.Charges);
        Assert.Equal("Netflix", charge.Name);
        Assert.Equal(WebApiFactory.Today, charge.Date);
    }

    [Fact]
    public async Task Get_ComputesPayroll_OnceSettingsHaveAPaydayDay()
    {
        await _client.PutAsJsonAsync(
            "/api/settings", new AppSettingsUpdateRequest(PaydayDay: 25, PaymentsPerYear: 12, ExtraPayMonths: 0, ReminderDaysBefore: 7, ReminderHour: 9));

        var body = await _client.GetFromJsonAsync<ForecastResponse>("/api/forecast", JsonOptions);

        Assert.NotNull(body);
        Assert.NotNull(body.Paydays);
        Assert.NotNull(body.BeforeNextPayday);
        Assert.NotNull(body.BetweenPaydays);
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

// A fresh WebApiFactory per test, like ForecastEndpointsTests/SummaryEndpointsTests — the full
// calendar aggregates every expense in the database, so an expense created by one test method
// would otherwise leak into another's "no expenses" assertions.
/// <summary>HTTP-level tests of <c>GET /api/calendar.ics</c> and <c>GET /api/expenses/{id}/calendar.ics</c> (spec 11.3, 7.4, Fase 5 mini-fase D).</summary>
public class CalendarEndpointsTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly WebApiFactory _factory = new();
    private readonly HttpClient _client;

    public CalendarEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    private async Task<int> CreateExpenseAsync(string name, decimal amount = 14.99m)
    {
        var request = new RecurringExpenseCreateRequest(name, ExpenseKind.Subscription, AnchorDate: WebApiFactory.Today, Amount: amount);
        var response = await _client.PostAsJsonAsync("/api/expenses", request, JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        return body!.Id;
    }

    [Fact]
    public async Task GetFullCalendar_Returns200_WithTheExactContentTypeAndDisposition()
    {
        var response = await _client.GetAsync("/api/calendar.ics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/calendar", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("subscription-manager.ics", response.Content.Headers.ContentDisposition?.FileName);
    }

    [Fact]
    public async Task GetFullCalendar_IsAnEmptyCalendar_WhenThereAreNoExpenses()
    {
        var body = await _client.GetStringAsync("/api/calendar.ics");

        Assert.Contains("BEGIN:VCALENDAR", body);
        Assert.Contains("END:VCALENDAR", body);
        Assert.DoesNotContain("BEGIN:VEVENT", body);
    }

    [Fact]
    public async Task GetFullCalendar_IncludesEveryExpensesCharges()
    {
        await CreateExpenseAsync("Netflix");
        await CreateExpenseAsync("Spotify");

        var body = await _client.GetStringAsync("/api/calendar.ics");

        Assert.Contains("SUMMARY:Cobro: Netflix", body);
        Assert.Contains("SUMMARY:Cobro: Spotify", body);
    }

    [Fact]
    public async Task GetExpenseCalendar_Returns404_WhenTheExpenseDoesNotExist()
    {
        var response = await _client.GetAsync("/api/expenses/999999/calendar.ics");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetExpenseCalendar_Returns200_WithTheExactContentTypeAndDisposition()
    {
        var id = await CreateExpenseAsync("Netflix");

        var response = await _client.GetAsync($"/api/expenses/{id}/calendar.ics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/calendar", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("subscription-manager.ics", response.Content.Headers.ContentDisposition?.FileName);
    }

    [Fact]
    public async Task GetExpenseCalendar_OnlyIncludesThatExpensesOwnEvents()
    {
        var netflixId = await CreateExpenseAsync("Netflix");
        await CreateExpenseAsync("Spotify");

        var body = await _client.GetStringAsync($"/api/expenses/{netflixId}/calendar.ics");

        Assert.Contains("SUMMARY:Cobro: Netflix", body);
        Assert.DoesNotContain("Spotify", body);
    }
}

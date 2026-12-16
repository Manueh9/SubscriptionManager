// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

// A fresh WebApiFactory per test, like SettingsEndpointsTests — the summary aggregates
// EVERY expense in the database, so a shared one would make these assertions depend on
// whatever other tests happened to create first.
public class SummaryEndpointsTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly WebApiFactory _factory = new();
    private readonly HttpClient _client;

    public SummaryEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Get_Returns200_WithAnEmptySummary_WhenThereAreNoExpenses()
    {
        var response = await _client.GetAsync("/api/summary");
        var body = await response.Content.ReadFromJsonAsync<SummaryResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal(0m, body.AnnualTotal);
        Assert.Equal(0, body.ActiveCount);
        Assert.Empty(body.ByKind);
        Assert.Empty(body.UpcomingEvents);
    }

    [Fact]
    public async Task Get_IncludesACreatedExpense_InTheTotals()
    {
        var request = new RecurringExpenseCreateRequest(
            "Netflix", ExpenseKind.Subscription, AnchorDate: WebApiFactory.Today, Amount: 10m);
        await _client.PostAsJsonAsync("/api/expenses", request);

        var body = await _client.GetFromJsonAsync<SummaryResponse>("/api/summary", JsonOptions);

        Assert.NotNull(body);
        Assert.Equal(1, body.ActiveCount);
        Assert.Equal(120m, body.AnnualTotal); // 10/month x 12
        Assert.Equal(10m, body.MonthlyTotal);

        var kind = Assert.Single(body.ByKind);
        Assert.Equal(ExpenseKind.Subscription, kind.Kind);
        var expenseSummary = Assert.Single(kind.Expenses);
        Assert.Equal("Netflix", expenseSummary.Name);
    }

    [Fact]
    public async Task Get_CountsAnIncompleteExpense_Separately()
    {
        await _client.PostAsJsonAsync("/api/expenses", new RecurringExpenseCreateRequest("Netflix", ExpenseKind.Subscription, Amount: 10m));

        var body = await _client.GetFromJsonAsync<SummaryResponse>("/api/summary", JsonOptions);

        Assert.NotNull(body);
        Assert.Equal(0, body.ActiveCount);
        Assert.Equal(1, body.IncompleteCount);
        Assert.Equal(0m, body.AnnualTotal);
    }
}

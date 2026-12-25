// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

// A fresh WebApiFactory per test — these endpoints care about whether *any* expense exists at
// all, which a shared database across test methods would make order-dependent.
/// <summary>HTTP-level tests of <c>POST /api/demo</c> and <c>DELETE /api/demo</c> (spec 11.4, 7.4, Fase 7 mini-fase B).</summary>
public class DemoEndpointsTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly WebApiFactory _factory = new();
    private readonly HttpClient _client;

    public DemoEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Post_Returns204_AndSeedsTheFourteenDemoExpenses()
    {
        var response = await _client.PostAsync("/api/demo", content: null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var expenses = await _client.GetFromJsonAsync<List<RecurringExpenseResponse>>("/api/expenses?status=all", JsonOptions);
        Assert.Equal(14, expenses!.Count);
        Assert.All(expenses, expense => Assert.True(expense.IsDemo));
    }

    [Fact]
    public async Task Post_EnablesDemoSettings()
    {
        await _client.PostAsync("/api/demo", content: null);

        var settings = await _client.GetFromJsonAsync<AppSettingsResponse>("/api/settings", JsonOptions);

        Assert.True(settings!.IsDemo);
        Assert.Equal(28, settings.PaydayDay);
        Assert.Equal(14, settings.PaymentsPerYear);
    }

    [Fact]
    public async Task Post_Returns409_WhenAnExpenseAlreadyExists()
    {
        await _client.PostAsJsonAsync("/api/expenses", new RecurringExpenseCreateRequest("Netflix", ExpenseKind.Subscription, Amount: 14.99m), JsonOptions);

        var response = await _client.PostAsync("/api/demo", content: null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Returns204_AndRemovesEveryDemoExpense()
    {
        await _client.PostAsync("/api/demo", content: null);

        var response = await _client.DeleteAsync("/api/demo");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var expenses = await _client.GetFromJsonAsync<List<RecurringExpenseResponse>>("/api/expenses?status=all", JsonOptions);
        Assert.Empty(expenses!);
    }

    [Fact]
    public async Task Delete_ResetsSettingsToTheirDefaults()
    {
        await _client.PostAsync("/api/demo", content: null);

        await _client.DeleteAsync("/api/demo");

        var settings = await _client.GetFromJsonAsync<AppSettingsResponse>("/api/settings", JsonOptions);

        Assert.False(settings!.IsDemo);
        Assert.Null(settings.PaydayDay);
        Assert.Equal(12, settings.PaymentsPerYear);
    }

    [Fact]
    public async Task Delete_LeavesARealExpenseUntouched()
    {
        var createResponse = await _client.PostAsJsonAsync("/api/expenses", new RecurringExpenseCreateRequest("Netflix", ExpenseKind.Subscription, Amount: 14.99m), JsonOptions);
        var created = await createResponse.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        var response = await _client.DeleteAsync("/api/demo");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var expense = await _client.GetAsync($"/api/expenses/{created!.Id}");
        Assert.Equal(HttpStatusCode.OK, expense.StatusCode);
    }
}

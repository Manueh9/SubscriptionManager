// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SubscriptionManager.API.Backup;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

// A fresh WebApiFactory per test, like ForecastEndpointsTests/CalendarEndpointsTests — the
// backup aggregates every expense (and the single AppSettings row) in the database.
/// <summary>HTTP-level tests of <c>GET /api/backup</c> (spec 11.1, 7.4, Fase 6 mini-fase A).</summary>
public class BackupEndpointTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly WebApiFactory _factory = new();
    private readonly HttpClient _client;

    public BackupEndpointTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Get_Returns200_WithTheExactContentTypeAndDatedFilename()
    {
        var response = await _client.GetAsync("/api/backup");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal($"subscription-manager-{WebApiFactory.Today:yyyy-MM-dd}.json", response.Content.Headers.ContentDisposition?.FileName);
    }

    [Fact]
    public async Task Get_HasTheExactFormatAndVersion_AndNoExpensesWhenNoneExist()
    {
        var document = await _client.GetFromJsonAsync<BackupDocument>("/api/backup", JsonOptions);

        Assert.NotNull(document);
        Assert.Equal("subscription-manager-backup", document.Format);
        Assert.Equal(1, document.Version);
        Assert.Empty(document.Expenses);
    }

    [Fact]
    public async Task Get_IncludesACreatedExpense_WithItsCharges()
    {
        var createRequest = new RecurringExpenseCreateRequest(
            "Netflix", ExpenseKind.Subscription, AnchorDate: WebApiFactory.Today, Amount: 14.99m);
        var createResponse = await _client.PostAsJsonAsync("/api/expenses", createRequest, JsonOptions);
        var created = await createResponse.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        await _client.PostAsJsonAsync($"/api/expenses/{created!.Id}/charges", new RegisterChargeRequest(WebApiFactory.Today, 14.99m), JsonOptions);

        var document = await _client.GetFromJsonAsync<BackupDocument>("/api/backup", JsonOptions);

        var backupExpense = Assert.Single(document!.Expenses);
        Assert.Equal("Netflix", backupExpense.Name);
        Assert.Single(backupExpense.Charges);
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

// A fresh WebApiFactory per test, like every other endpoint test whose commit touches the
// whole RecurringExpenses table — consistent with ImportsCommitEndpointTests/CalendarEndpointTests.
/// <summary>HTTP-level tests of <c>POST /api/import/wallos/preview</c> and <c>POST /api/import/wallos/commit</c> (spec 11.2, 7.4, Fase 6 mini-fase D).</summary>
public class WallosImportEndpointTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly WebApiFactory _factory = new();
    private readonly HttpClient _client;

    public WallosImportEndpointTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    private static MultipartFormDataContent BuildUpload(string jsonContent, string fileName = "wallos.json")
    {
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(jsonContent)), "file", fileName);

        return form;
    }

    [Fact]
    public async Task Preview_Returns400_ForInvalidJson()
    {
        var response = await _client.PostAsync("/api/import/wallos/preview", BuildUpload("not json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Preview_Returns200_WithEveryMappedField_ForAFormatASubscription()
    {
        const string json = """
            [{
              "Name": "Netflix",
              "Price": "$12.99",
              "Payment Cycle": "Monthly",
              "Next Payment": "2027-02-15",
              "State": "Enabled",
              "Active": "Yes",
              "Notes": "Shared with family",
              "URL": "https://netflix.com",
              "Category": "entertainment"
            }]
            """;

        var response = await _client.PostAsync("/api/import/wallos/preview", BuildUpload(json));
        var body = await response.Content.ReadFromJsonAsync<WallosPreviewResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var candidate = Assert.Single(body!.Candidates);
        Assert.Equal("Netflix", candidate.Name);
        Assert.Equal(ExpenseKind.Subscription, candidate.Kind);
        Assert.Equal(1, candidate.IntervalCount);
        Assert.Equal(IntervalUnit.Month, candidate.IntervalUnit);
        Assert.Equal(12.99m, candidate.Amount);
        Assert.Equal(new DateOnly(2027, 2, 15), candidate.AnchorDate);
        Assert.Equal(ExpenseStatus.Active, candidate.Status);
        Assert.Equal("Shared with family\nhttps://netflix.com", candidate.Description);
        Assert.Contains("Importe en otra moneda (USD): revísalo", candidate.Warnings);
    }

    [Fact]
    public async Task Preview_FlagsAnUnrecognizedCycle()
    {
        const string json = """[{"name":"Mystery Charge","price":"9.99","cycle":"fortnights","frequency":"1"}]""";

        var body = await (await _client.PostAsync("/api/import/wallos/preview", BuildUpload(json)))
            .Content.ReadFromJsonAsync<WallosPreviewResponse>(JsonOptions);

        var candidate = Assert.Single(body!.Candidates);
        Assert.Contains("Ciclo no reconocido: revísalo", candidate.Warnings);
    }

    [Fact]
    public async Task Commit_CreatesTheChosenExpenses_AsFixedAmount()
    {
        var request = new WallosCommitRequest([
            new WallosCommitCandidateRequest("Netflix", ExpenseKind.Subscription, null, null, null, 1, IntervalUnit.Month, 12.99m, WebApiFactory.Today, ExpenseStatus.Active, "")
        ]);

        var response = await _client.PostAsJsonAsync("/api/import/wallos/commit", request, JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<WallosCommitResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expenseId = Assert.Single(body!.CreatedExpenseIds);

        var expense = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{expenseId}", JsonOptions);
        Assert.Equal("Netflix", expense!.Name);
        Assert.Equal(AmountMode.Fixed, expense.AmountMode);
        Assert.Equal(12.99m, expense.Amount);
    }

    [Fact]
    public async Task Commit_RestoresANonActiveStatus()
    {
        var request = new WallosCommitRequest([
            new WallosCommitCandidateRequest("Old Gym", ExpenseKind.Subscription, null, null, null, 1, IntervalUnit.Month, 29.99m, WebApiFactory.Today, ExpenseStatus.Cancelled, "")
        ]);

        var response = await _client.PostAsJsonAsync("/api/import/wallos/commit", request, JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<WallosCommitResponse>(JsonOptions);
        var expenseId = Assert.Single(body!.CreatedExpenseIds);

        var expense = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{expenseId}", JsonOptions);
        Assert.Equal(ExpenseStatus.Cancelled, expense!.Status);
    }

    [Fact]
    public async Task Commit_FallsBackToTheKindsDefaultColorAndIcon_WhenNeitherIsGiven()
    {
        var request = new WallosCommitRequest([
            new WallosCommitCandidateRequest("Unknown Service", ExpenseKind.Utility, AccentColor: null, Icon: null, CatalogId: null, 1, IntervalUnit.Month, 40m, WebApiFactory.Today, ExpenseStatus.Active, "")
        ]);

        var response = await _client.PostAsJsonAsync("/api/import/wallos/commit", request, JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<WallosCommitResponse>(JsonOptions);
        var expenseId = Assert.Single(body!.CreatedExpenseIds);

        var expense = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{expenseId}", JsonOptions);
        Assert.False(string.IsNullOrEmpty(expense!.AccentColor));
        Assert.False(string.IsNullOrEmpty(expense.Icon));
    }
}

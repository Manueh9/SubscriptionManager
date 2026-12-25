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

// A fresh WebApiFactory per test — these endpoints care about whether *any* expense exists at
// all, which a shared database across test methods would make order-dependent.
/// <summary>HTTP-level tests of <c>POST /api/demo</c> and <c>DELETE /api/demo</c> (spec 11.4, 7.4, Fase 7 mini-fases B-C).</summary>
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

    // ---- Mini-fase C: propagating IsDemo to whatever the user creates while the demo lasts ----

    [Fact]
    public async Task Create_MarksTheNewExpenseAsDemo_WhileDemoModeIsActive()
    {
        await _client.PostAsync("/api/demo", content: null);

        var response = await _client.PostAsJsonAsync("/api/expenses", new RecurringExpenseCreateRequest("Disney+", ExpenseKind.Subscription, Amount: 8.99m), JsonOptions);
        var created = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        Assert.True(created!.IsDemo);
    }

    [Fact]
    public async Task Create_DoesNotMarkTheNewExpenseAsDemo_WhenDemoModeIsNotActive()
    {
        var response = await _client.PostAsJsonAsync("/api/expenses", new RecurringExpenseCreateRequest("Netflix", ExpenseKind.Subscription, Amount: 14.99m), JsonOptions);
        var created = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        Assert.False(created!.IsDemo);
    }

    [Fact]
    public async Task RegisterCharge_MarksTheNewChargeAsDemo_WhileDemoModeIsActive()
    {
        await _client.PostAsync("/api/demo", content: null);

        var netflix = (await _client.GetFromJsonAsync<List<RecurringExpenseResponse>>("/api/expenses?status=all", JsonOptions))!
            .Single(expense => expense.Name == "Netflix");

        var response = await _client.PostAsJsonAsync($"/api/expenses/{netflix.Id}/charges", new RegisterChargeRequest(WebApiFactory.Today, 14.99m), JsonOptions);
        var created = await response.Content.ReadFromJsonAsync<ChargeRecordResponse>(JsonOptions);

        Assert.True(created!.IsDemo);
    }

    [Fact]
    public async Task ImportsCommit_MarksTheNewExpenseAndItsChargesAsDemo_WhileDemoModeIsActive()
    {
        await _client.PostAsync("/api/demo", content: null);

        // A concept that matches no catalog item at all, so the bank importer's commit always
        // creates a brand-new expense here — none of the 14 demo expenses can intercept it via
        // a catalogId/name+kind merge (spec 9.8, mini-fase H2).
        const string csv =
            "Fecha;Concepto;Importe\n" +
            "05/10/2025;SERVICIO DE PRUEBA DEMO XYZ;-7,50\n" +
            "05/11/2025;SERVICIO DE PRUEBA DEMO XYZ;-7,50\n" +
            "05/12/2025;SERVICIO DE PRUEBA DEMO XYZ;-7,50\n" +
            "05/01/2026;SERVICIO DE PRUEBA DEMO XYZ;-7,50\n";

        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "file", "movimientos.csv");

        var upload = await _client.PostAsync("/api/imports", form);
        var session = await upload.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);

        var detectionsResponse = await _client.GetAsync($"/api/imports/{session!.ImportId}/detections");
        var detections = await detectionsResponse.Content.ReadFromJsonAsync<ImportDetectionsResponse>(JsonOptions);
        var detection = detections!.Detections.Single();

        var commitRequest = new CommitImportRequest([
            new CommitDetectionRequest(
                detection.Name, detection.Kind, detection.AccentColor, detection.Icon, detection.IntervalCount, detection.IntervalUnit,
                detection.AmountMode, detection.Amount, detection.AnchorDate, detection.ActiveMonthsSuggestion, detection.CatalogId, detection.Movements)
        ]);

        var commitResponse = await _client.PostAsJsonAsync($"/api/imports/{session.ImportId}/commit", commitRequest, JsonOptions);
        var commitBody = await commitResponse.Content.ReadFromJsonAsync<CommitImportResponse>(JsonOptions);
        var expenseId = Assert.Single(commitBody!.CreatedExpenseIds);

        var expense = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{expenseId}", JsonOptions);
        Assert.True(expense!.IsDemo);
        Assert.NotEmpty(expense.Charges);
        Assert.All(expense.Charges, charge => Assert.True(charge.IsDemo));
    }

    [Fact]
    public async Task WallosCommit_MarksTheNewExpenseAsDemo_WhileDemoModeIsActive()
    {
        await _client.PostAsync("/api/demo", content: null);

        var request = new WallosCommitRequest([
            new WallosCommitCandidateRequest(
                "Demo-only Service", ExpenseKind.Subscription, null, null, null, 1, IntervalUnit.Month, 12.99m, WebApiFactory.Today, ExpenseStatus.Active, "")
        ]);

        var response = await _client.PostAsJsonAsync("/api/import/wallos/commit", request, JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<WallosCommitResponse>(JsonOptions);
        var expenseId = Assert.Single(body!.CreatedExpenseIds);

        var expense = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{expenseId}", JsonOptions);
        Assert.True(expense!.IsDemo);
    }
}

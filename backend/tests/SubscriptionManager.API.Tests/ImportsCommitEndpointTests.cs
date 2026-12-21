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

// A fresh WebApiFactory (and database) per test, not a shared IClassFixture<WebApiFactory> —
// since mini-fase H2, Commit looks up existing expenses by catalogId/name+kind across the
// whole RecurringExpenses table, so a "Netflix" created by one test would otherwise leak into
// the next test's merge-or-create decision.
/// <summary>HTTP-level tests of <c>POST /api/imports/{id}/commit</c> (spec 9.8, mini-fases H1-H3).</summary>
public class ImportsCommitEndpointTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly WebApiFactory _factory = new();
    private readonly HttpClient _client;

    public ImportsCommitEndpointTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    private static MultipartFormDataContent BuildUpload(string csvContent, string fileName = "movimientos.csv")
    {
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(csvContent)), "file", fileName);

        return form;
    }

    private static CommitDetectionRequest ToCommitRequest(RecurringChargeDetectionResponse detection) => new(
        detection.Name,
        detection.Kind,
        detection.AccentColor,
        detection.Icon,
        detection.IntervalCount,
        detection.IntervalUnit,
        detection.AmountMode,
        detection.Amount,
        detection.AnchorDate,
        detection.ActiveMonthsSuggestion,
        detection.CatalogId,
        detection.Movements);

    private async Task<(string ImportId, RecurringChargeDetectionResponse Detection)> UploadAndDetectOneNetflixSubscription()
    {
        const string csv =
            "Fecha;Concepto;Importe\n" +
            "05/10/2025;NETFLIX.COM;-12,99\n" +
            "05/11/2025;NETFLIX.COM;-12,99\n" +
            "05/12/2025;NETFLIX.COM;-12,99\n" +
            "05/01/2026;NETFLIX.COM;-12,99\n";

        var upload = await _client.PostAsync("/api/imports", BuildUpload(csv));
        var session = await upload.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);

        var detectionsResponse = await _client.GetAsync($"/api/imports/{session!.ImportId}/detections");
        var detections = await detectionsResponse.Content.ReadFromJsonAsync<ImportDetectionsResponse>(JsonOptions);

        return (session.ImportId, detections!.Detections.Single());
    }

    [Fact]
    public async Task Commit_CreatesANewExpenseWithItsCharges()
    {
        var (importId, detection) = await UploadAndDetectOneNetflixSubscription();
        var request = new CommitImportRequest([ToCommitRequest(detection)]);

        var response = await _client.PostAsJsonAsync($"/api/imports/{importId}/commit", request, JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<CommitImportResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expenseId = Assert.Single(body!.CreatedExpenseIds);
        Assert.Empty(body.UpdatedExpenseIds);

        var expense = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{expenseId}", JsonOptions);
        Assert.Equal("Netflix", expense!.Name);
        Assert.Equal("netflix", expense.CatalogId);
        Assert.Equal(12.99m, expense.Amount);
        Assert.Equal(4, expense.Charges.Count);
        Assert.All(expense.Charges, charge => Assert.Equal(ChargeSource.BankImport, charge.Source));
        Assert.All(expense.Charges, charge => Assert.Equal(12.99m, charge.Amount));
        Assert.Contains(expense.Charges, charge => charge.BankConcept == "NETFLIX.COM");
    }

    [Fact]
    public async Task Commit_DeletesTheSession_SoDetectionsAreNoLongerReachable()
    {
        var (importId, detection) = await UploadAndDetectOneNetflixSubscription();
        var request = new CommitImportRequest([ToCommitRequest(detection)]);

        await _client.PostAsJsonAsync($"/api/imports/{importId}/commit", request, JsonOptions);
        var afterCommit = await _client.GetAsync($"/api/imports/{importId}/detections");

        Assert.Equal(HttpStatusCode.NotFound, afterCommit.StatusCode);
    }

    [Fact]
    public async Task Commit_Returns404_WithTheExpiredSessionMessage_WhenTheSessionDoesNotExist()
    {
        var request = new CommitImportRequest([]);

        var response = await _client.PostAsJsonAsync("/api/imports/does-not-exist/commit", request, JsonOptions);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("La importación ha caducado. Vuelve a subir el fichero.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Commit_CreatesOneExpensePerAcceptedDetection()
    {
        const string csv =
            "Fecha;Concepto;Importe\n" +
            "05/10/2025;NETFLIX.COM;-12,99\n" +
            "05/11/2025;NETFLIX.COM;-12,99\n" +
            "05/12/2025;NETFLIX.COM;-12,99\n" +
            "05/01/2026;NETFLIX.COM;-12,99\n" +
            "06/10/2025;SPOTIFY;-9,99\n" +
            "06/11/2025;SPOTIFY;-9,99\n" +
            "06/12/2025;SPOTIFY;-9,99\n" +
            "06/01/2026;SPOTIFY;-9,99\n";

        var upload = await _client.PostAsync("/api/imports", BuildUpload(csv));
        var session = await upload.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);

        var detectionsResponse = await _client.GetAsync($"/api/imports/{session!.ImportId}/detections");
        var detections = await detectionsResponse.Content.ReadFromJsonAsync<ImportDetectionsResponse>(JsonOptions);
        Assert.Equal(2, detections!.Detections.Count);

        var request = new CommitImportRequest(detections.Detections.Select(ToCommitRequest).ToList());
        var response = await _client.PostAsJsonAsync($"/api/imports/{session.ImportId}/commit", request, JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<CommitImportResponse>(JsonOptions);

        Assert.Equal(2, body!.CreatedExpenseIds.Count);
        Assert.Equal(body.CreatedExpenseIds.Distinct().Count(), body.CreatedExpenseIds.Count);
    }

    [Fact]
    public async Task Commit_MergesIntoTheExistingExpense_WhenACatalogIdMatches()
    {
        var (firstImportId, firstDetection) = await UploadAndDetectOneNetflixSubscription();
        var firstResponse = await _client.PostAsJsonAsync($"/api/imports/{firstImportId}/commit", new CommitImportRequest([ToCommitRequest(firstDetection)]), JsonOptions);
        var firstBody = await firstResponse.Content.ReadFromJsonAsync<CommitImportResponse>(JsonOptions);
        var expenseId = Assert.Single(firstBody!.CreatedExpenseIds);

        // A later statement with two brand-new Netflix charges, re-imported in a second session.
        const string csv =
            "Fecha;Concepto;Importe\n" +
            "05/02/2026;NETFLIX.COM;-12,99\n" +
            "05/03/2026;NETFLIX.COM;-12,99\n";
        var upload = await _client.PostAsync("/api/imports", BuildUpload(csv));
        var session = await upload.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);
        var detectionsResponse = await _client.GetAsync($"/api/imports/{session!.ImportId}/detections");
        var detections = await detectionsResponse.Content.ReadFromJsonAsync<ImportDetectionsResponse>(JsonOptions);
        var detection = Assert.Single(detections!.Detections);

        var response = await _client.PostAsJsonAsync($"/api/imports/{session.ImportId}/commit", new CommitImportRequest([ToCommitRequest(detection)]), JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<CommitImportResponse>(JsonOptions);

        Assert.Empty(body!.CreatedExpenseIds);
        var updatedId = Assert.Single(body.UpdatedExpenseIds);
        Assert.Equal(expenseId, updatedId);

        var expense = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{expenseId}", JsonOptions);
        Assert.Equal(6, expense!.Charges.Count);
    }

    [Fact]
    public async Task Commit_SkipsChargesAlreadyOnRecord_WhenReimportingOverlappingMovements()
    {
        var (firstImportId, firstDetection) = await UploadAndDetectOneNetflixSubscription();
        var firstResponse = await _client.PostAsJsonAsync($"/api/imports/{firstImportId}/commit", new CommitImportRequest([ToCommitRequest(firstDetection)]), JsonOptions);
        var firstBody = await firstResponse.Content.ReadFromJsonAsync<CommitImportResponse>(JsonOptions);
        var expenseId = Assert.Single(firstBody!.CreatedExpenseIds);

        // Same four movements re-imported in a second session: none of them are new.
        var (secondImportId, secondDetection) = await UploadAndDetectOneNetflixSubscription();
        var response = await _client.PostAsJsonAsync($"/api/imports/{secondImportId}/commit", new CommitImportRequest([ToCommitRequest(secondDetection)]), JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<CommitImportResponse>(JsonOptions);

        Assert.Empty(body!.CreatedExpenseIds);
        Assert.Equal(expenseId, Assert.Single(body.UpdatedExpenseIds));

        var expense = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{expenseId}", JsonOptions);
        Assert.Equal(4, expense!.Charges.Count);
    }

    [Fact]
    public async Task Commit_ReportsAPriceChangeCandidate_WhenAFixedExpensesLatestImportedAmountDiffers()
    {
        var (firstImportId, firstDetection) = await UploadAndDetectOneNetflixSubscription();
        var firstResponse = await _client.PostAsJsonAsync($"/api/imports/{firstImportId}/commit", new CommitImportRequest([ToCommitRequest(firstDetection)]), JsonOptions);
        var firstBody = await firstResponse.Content.ReadFromJsonAsync<CommitImportResponse>(JsonOptions);
        var expenseId = Assert.Single(firstBody!.CreatedExpenseIds);

        // Netflix raises its price: the same subscription, now at a higher amount.
        const string csv =
            "Fecha;Concepto;Importe\n" +
            "05/02/2026;NETFLIX.COM;-13,99\n" +
            "05/03/2026;NETFLIX.COM;-13,99\n" +
            "05/04/2026;NETFLIX.COM;-13,99\n" +
            "05/05/2026;NETFLIX.COM;-13,99\n";
        var upload = await _client.PostAsync("/api/imports", BuildUpload(csv));
        var session = await upload.Content.ReadFromJsonAsync<ImportSessionResponse>(JsonOptions);
        var detectionsResponse = await _client.GetAsync($"/api/imports/{session!.ImportId}/detections");
        var detections = await detectionsResponse.Content.ReadFromJsonAsync<ImportDetectionsResponse>(JsonOptions);
        var detection = Assert.Single(detections!.Detections);

        var response = await _client.PostAsJsonAsync($"/api/imports/{session.ImportId}/commit", new CommitImportRequest([ToCommitRequest(detection)]), JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<CommitImportResponse>(JsonOptions);

        var candidate = Assert.Single(body!.PriceChangeCandidates);
        Assert.Equal(expenseId, candidate.ExpenseId);
        Assert.Equal(12.99m, candidate.CurrentAmount);
        Assert.Equal(13.99m, candidate.NewAmount);

        // Spec 9.8: reported only — the commit endpoint never changes Amount itself.
        var expense = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{expenseId}", JsonOptions);
        Assert.Equal(12.99m, expense!.Amount);
    }

    [Fact]
    public async Task Commit_CreatesAnIncompleteExpense_ForEachAcceptedAnnualCatalogId()
    {
        var (importId, _) = await UploadAndDetectOneNetflixSubscription();
        var detectionsResponse = await _client.GetAsync($"/api/imports/{importId}/detections");
        var detections = await detectionsResponse.Content.ReadFromJsonAsync<ImportDetectionsResponse>(JsonOptions);
        Assert.Contains(detections!.AnnualSuggestions.Items, item => item.Id == "ibi");

        var request = new CommitImportRequest([], ["ibi"]);
        var response = await _client.PostAsJsonAsync($"/api/imports/{importId}/commit", request, JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<CommitImportResponse>(JsonOptions);

        var expenseId = Assert.Single(body!.CreatedExpenseIds);

        var expense = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{expenseId}", JsonOptions);
        Assert.Equal("IBI", expense!.Name);
        Assert.Equal(ExpenseKind.Tax, expense.Kind);
        Assert.Equal("ibi", expense.CatalogId);
        Assert.Null(expense.Amount);
        Assert.Null(expense.AnchorDate);
        Assert.True(expense.IsIncomplete);
    }

    [Fact]
    public async Task Commit_IgnoresAnAcceptedAnnualCatalogId_ThatDoesNotExist()
    {
        var (importId, _) = await UploadAndDetectOneNetflixSubscription();

        var request = new CommitImportRequest([], ["does-not-exist"]);
        var response = await _client.PostAsJsonAsync($"/api/imports/{importId}/commit", request, JsonOptions);
        var body = await response.Content.ReadFromJsonAsync<CommitImportResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(body!.CreatedExpenseIds);
    }
}

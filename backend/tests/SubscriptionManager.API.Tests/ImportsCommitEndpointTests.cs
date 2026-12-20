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

/// <summary>HTTP-level tests of <c>POST /api/imports/{id}/commit</c> (spec 9.8, mini-fase H1 — no merge-with-existing-expense or accepted annual suggestions yet).</summary>
public class ImportsCommitEndpointTests : IClassFixture<WebApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly HttpClient _client;

    public ImportsCommitEndpointTests(WebApiFactory factory) => _client = factory.CreateClient();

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
}

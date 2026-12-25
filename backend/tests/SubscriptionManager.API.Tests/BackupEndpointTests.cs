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
// backup aggregates every expense (and the single AppSettings row) in the database, and
// restoring replaces that same database wholesale.
/// <summary>HTTP-level tests of <c>GET /api/backup</c> and <c>POST /api/backup/restore</c> (spec 11.1, 7.4, Fase 6 mini-fases A-B).</summary>
public class BackupEndpointTests : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly WebApiFactory _factory = new();
    private readonly HttpClient _client;

    public BackupEndpointTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    private static MultipartFormDataContent BuildUpload(byte[] content, string fileName = "backup.json")
    {
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(content), "file", fileName);

        return form;
    }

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

    [Fact]
    public async Task Restore_Returns400_ForInvalidJson()
    {
        var response = await _client.PostAsync("/api/backup/restore", BuildUpload("not json"u8.ToArray()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Restore_Returns400_ForAnUnrecognizedFormat()
    {
        var document = new BackupDocument("not-a-backup", 1, DateTime.UtcNow, new BackupSettings(null, 12, 0, 7, 9, false), [], []);
        var json = JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions);

        var response = await _client.PostAsync("/api/backup/restore", BuildUpload(json));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Restore_Returns400_ForAnUnsupportedVersion()
    {
        var document = new BackupDocument("subscription-manager-backup", 999, DateTime.UtcNow, new BackupSettings(null, 12, 0, 7, 9, false), [], []);
        var json = JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions);

        var response = await _client.PostAsync("/api/backup/restore", BuildUpload(json));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Restore_Returns204_AndReplacesAllCurrentData_WithTheBackupContents()
    {
        // A paused expense with a recorded price change, plus custom settings.
        var createResponse = await _client.PostAsJsonAsync(
            "/api/expenses", new RecurringExpenseCreateRequest("Netflix", ExpenseKind.Subscription, AnchorDate: WebApiFactory.Today, Amount: 12.99m), JsonOptions);
        var created = await createResponse.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        await _client.PutAsJsonAsync($"/api/expenses/{created!.Id}", new RecurringExpenseUpdateRequest(
            Name: "Netflix", Kind: ExpenseKind.Subscription, Description: "", IntervalCount: 1, IntervalUnit: IntervalUnit.Month,
            AnchorDate: WebApiFactory.Today, ActiveMonths: null, StartDate: null, EndDate: null, Amount: 14.99m,
            CommitmentEndDate: null, EarlyCancellationFee: null, PromoEndDate: null, PriceAfterPromo: null, TrialEndDate: null,
            NoticeAmount: null, NoticeUnit: null, RemindBeforeCharge: true, RemindBeforeDeadline: true,
            AccentColor: created.AccentColor, Icon: created.Icon, CatalogId: null), JsonOptions);

        await _client.PostAsJsonAsync($"/api/expenses/{created.Id}/status", new ChangeExpenseStatusRequest(ExpenseStatus.Paused), JsonOptions);
        await _client.PutAsJsonAsync("/api/settings", new AppSettingsUpdateRequest(PaydayDay: 25, PaymentsPerYear: 12, ExtraPayMonths: 0, ReminderDaysBefore: 10, ReminderHour: 8), JsonOptions);

        var backupBytes = await _client.GetByteArrayAsync("/api/backup");

        // Changes made *after* the backup was taken — restoring must wipe these out.
        await _client.PostAsJsonAsync("/api/expenses", new RecurringExpenseCreateRequest("Spotify", ExpenseKind.Subscription, Amount: 9.99m), JsonOptions);
        await _client.PutAsJsonAsync("/api/settings", new AppSettingsUpdateRequest(PaydayDay: 1, PaymentsPerYear: 14, ExtraPayMonths: (1 << 5) | (1 << 11), ReminderDaysBefore: 1, ReminderHour: 0), JsonOptions);

        var restoreResponse = await _client.PostAsync("/api/backup/restore", BuildUpload(backupBytes));
        Assert.Equal(HttpStatusCode.NoContent, restoreResponse.StatusCode);

        var expenses = await _client.GetFromJsonAsync<List<RecurringExpenseResponse>>("/api/expenses?status=all", JsonOptions);
        var restoredExpense = Assert.Single(expenses!);
        Assert.Equal("Netflix", restoredExpense.Name);
        Assert.Equal(ExpenseStatus.Paused, restoredExpense.Status);
        Assert.Equal(14.99m, restoredExpense.Amount);

        var detail = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{restoredExpense.Id}", JsonOptions);
        var priceHistory = Assert.Single(detail!.PriceHistory);
        Assert.Equal(12.99m, priceHistory.OldPrice);
        Assert.Equal(14.99m, priceHistory.NewPrice);

        var settings = await _client.GetFromJsonAsync<AppSettingsResponse>("/api/settings", JsonOptions);
        Assert.Equal(25, settings!.PaydayDay);
        Assert.Equal(10, settings.ReminderDaysBefore);
        Assert.Equal(8, settings.ReminderHour);
    }
}

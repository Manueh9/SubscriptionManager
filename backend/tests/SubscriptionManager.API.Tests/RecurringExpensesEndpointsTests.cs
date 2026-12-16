// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

public class RecurringExpensesEndpointsTests : IClassFixture<WebApiFactory>
{
    private readonly HttpClient _client;

    public RecurringExpensesEndpointsTests(WebApiFactory factory) => _client = factory.CreateClient();

    private static RecurringExpenseCreateRequest NewRequest(
        string? name = null,
        ExpenseKind kind = ExpenseKind.Subscription,
        decimal? amount = 9.99m) =>
        new(name ?? $"Netflix-{Guid.NewGuid()}", kind, Amount: amount);

    [Fact]
    public async Task Create_Returns201_WithTheCreatedExpense()
    {
        var request = NewRequest() with { AnchorDate = new DateOnly(2026, 1, 1) };

        var response = await _client.PostAsJsonAsync("/api/expenses", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>();
        Assert.NotNull(body);
        Assert.Equal(request.Name, body.Name);
        Assert.Equal(ExpenseStatus.Active, body.Status);
        Assert.Equal("#8C9BB4", body.AccentColor); // Subscription default
        Assert.Equal("play", body.Icon);
        Assert.False(body.IsIncomplete);
    }

    [Fact]
    public async Task Create_Returns400_WhenNameIsEmpty()
    {
        var request = NewRequest(name: "   ");

        var response = await _client.PostAsJsonAsync("/api/expenses", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_Returns400_WhenKindIsNotADefinedValue()
    {
        var response = await _client.PostAsJsonAsync("/api/expenses", new { name = "Netflix", kind = 999 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_MarksAnExpenseWithoutAnAnchorDate_AsIncomplete()
    {
        var request = NewRequest();

        var response = await _client.PostAsJsonAsync("/api/expenses", request);
        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>();

        Assert.NotNull(body);
        Assert.True(body.IsIncomplete);
        Assert.Contains("AnchorDate", body.MissingFields);
    }

    [Fact]
    public async Task GetById_ReturnsTheExpense_WithEmptyChargesAndPriceHistory()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>();

        var response = await _client.GetAsync($"/api/expenses/{createdBody!.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var detail = await response.Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>();
        Assert.NotNull(detail);
        Assert.Equal(createdBody.Id, detail.Id);
        Assert.Empty(detail.Charges);
        Assert.Empty(detail.PriceHistory);
    }

    [Fact]
    public async Task GetById_Returns404_WhenTheExpenseDoesNotExist() =>
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/expenses/999999")).StatusCode);

    [Fact]
    public async Task Delete_Returns204_ThenGetByIdReturns404()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>();

        var deleteResponse = await _client.DeleteAsync($"/api/expenses/{createdBody!.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getResponse = await _client.GetAsync($"/api/expenses/{createdBody.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task Delete_Returns404_WhenTheExpenseDoesNotExist() =>
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync("/api/expenses/999999")).StatusCode);

    [Fact]
    public async Task Get_Returns400_WhenStatusIsNotRecognized() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/expenses?status=sideways")).StatusCode);

    private static RecurringExpenseUpdateRequest UpdateRequestFor(RecurringExpenseResponse expense, decimal? amount) => new(
        expense.Name, expense.Kind, expense.Description, expense.IntervalCount, expense.IntervalUnit,
        expense.AnchorDate, expense.ActiveMonths, expense.StartDate, expense.EndDate, amount,
        expense.CommitmentEndDate, expense.EarlyCancellationFee, expense.PromoEndDate, expense.PriceAfterPromo, expense.TrialEndDate,
        expense.NoticeAmount, expense.NoticeUnit, expense.RemindBeforeCharge, expense.RemindBeforeDeadline,
        expense.AccentColor, expense.Icon, expense.CatalogId);

    [Fact]
    public async Task Update_Returns200_AndDoesNotCreatePriceHistory_WhenAmountIsUnchanged()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest(amount: 9.99m));
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;

        var request = UpdateRequestFor(createdBody, amount: 9.99m) with { Name = "Netflix renombrado" };
        var response = await _client.PutAsJsonAsync($"/api/expenses/{createdBody.Id}", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>();
        Assert.Equal("Netflix renombrado", updated!.Name);

        var detail = await (await _client.GetAsync($"/api/expenses/{createdBody.Id}")).Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>();
        Assert.Empty(detail!.PriceHistory);
    }

    [Fact]
    public async Task Update_CreatesPriceHistory_WhenAmountChangesOnAFixedExpense()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest(amount: 9.99m));
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;

        var request = UpdateRequestFor(createdBody, amount: 14.99m);
        var response = await _client.PutAsJsonAsync($"/api/expenses/{createdBody.Id}", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>();
        Assert.Equal(14.99m, updated!.Amount);

        var detail = await (await _client.GetAsync($"/api/expenses/{createdBody.Id}")).Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>();
        var priceHistory = Assert.Single(detail!.PriceHistory);
        Assert.Equal(9.99m, priceHistory.OldPrice);
        Assert.Equal(14.99m, priceHistory.NewPrice);
    }

    [Fact]
    public async Task Update_CompletesAnIncompleteAmount_WithoutCreatingPriceHistory()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest(amount: null));
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;

        var request = UpdateRequestFor(createdBody, amount: 9.99m);
        var response = await _client.PutAsJsonAsync($"/api/expenses/{createdBody.Id}", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var detail = await (await _client.GetAsync($"/api/expenses/{createdBody.Id}")).Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>();
        Assert.Equal(9.99m, detail!.Amount);
        Assert.Empty(detail.PriceHistory);
    }

    [Fact]
    public async Task Update_Returns404_WhenTheExpenseDoesNotExist()
    {
        var request = NewRequest();
        var updateRequest = new RecurringExpenseUpdateRequest(
            request.Name, request.Kind, request.Description, request.IntervalCount, request.IntervalUnit,
            null, null, null, null, request.Amount, null, null, null, null, null, null, null, true, true,
            "#123456", "wifi", null);

        var response = await _client.PutAsJsonAsync("/api/expenses/999999", updateRequest);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_Returns200_WithTheNewStatus()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;

        var response = await _client.PostAsJsonAsync(
            $"/api/expenses/{createdBody.Id}/status", new ChangeExpenseStatusRequest(ExpenseStatus.Paused));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>();
        Assert.Equal(ExpenseStatus.Paused, updated!.Status);
    }

    [Fact]
    public async Task ChangeStatus_Returns400_WhenTheNewStatusEqualsTheCurrentOne()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;

        var response = await _client.PostAsJsonAsync(
            $"/api/expenses/{createdBody.Id}/status", new ChangeExpenseStatusRequest(ExpenseStatus.Active));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_Returns404_WhenTheExpenseDoesNotExist()
    {
        var response = await _client.PostAsJsonAsync("/api/expenses/999999/status", new ChangeExpenseStatusRequest(ExpenseStatus.Paused));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RegisterCharge_Returns201_AndTheChargeShowsUpInTheDetail()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;

        var request = new RegisterChargeRequest(new DateOnly(2026, 11, 26), 61.40m);
        var response = await _client.PostAsJsonAsync($"/api/expenses/{createdBody.Id}/charges", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var charge = await response.Content.ReadFromJsonAsync<ChargeRecordResponse>();
        Assert.Equal(ChargeSource.Manual, charge!.Source);
        Assert.Equal(61.40m, charge.Amount);

        var detail = await (await _client.GetAsync($"/api/expenses/{createdBody.Id}")).Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>();
        var detailCharge = Assert.Single(detail!.Charges);
        Assert.Equal(charge.Id, detailCharge.Id);
    }

    [Fact]
    public async Task RegisterCharge_Returns400_WhenAmountIsNotPositive()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;

        var response = await _client.PostAsJsonAsync(
            $"/api/expenses/{createdBody.Id}/charges", new RegisterChargeRequest(new DateOnly(2026, 11, 26), 0m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterCharge_Returns404_WhenTheExpenseDoesNotExist()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/expenses/999999/charges", new RegisterChargeRequest(new DateOnly(2026, 11, 26), 9.99m));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeleteCharge_Returns204_AndTheChargeIsGoneFromTheDetail()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;

        var chargeResponse = await _client.PostAsJsonAsync(
            $"/api/expenses/{createdBody.Id}/charges", new RegisterChargeRequest(new DateOnly(2026, 11, 26), 9.99m));
        var charge = (await chargeResponse.Content.ReadFromJsonAsync<ChargeRecordResponse>())!;

        var deleteResponse = await _client.DeleteAsync($"/api/expenses/{createdBody.Id}/charges/{charge.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var detail = await (await _client.GetAsync($"/api/expenses/{createdBody.Id}")).Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>();
        Assert.Empty(detail!.Charges);
    }

    [Fact]
    public async Task DeleteCharge_Returns404_WhenTheChargeDoesNotExist()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;

        var response = await _client.DeleteAsync($"/api/expenses/{createdBody.Id}/charges/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

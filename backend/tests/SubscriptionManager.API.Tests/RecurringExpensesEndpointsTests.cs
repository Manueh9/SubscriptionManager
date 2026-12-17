// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

public class RecurringExpensesEndpointsTests : IClassFixture<WebApiFactory>
{
    // HttpContent.ReadFromJsonAsync<T>() uses JsonSerializerOptions.Default when no options
    // are passed — it knows nothing about Program.cs's own AddJsonOptions (that only
    // configures the server's MVC formatters). The server now writes enums as strings
    // ("status": "Active"), so these tests need the same converter to read them back.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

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

        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);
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
        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        Assert.NotNull(body);
        Assert.True(body.IsIncomplete);
        Assert.Contains("AnchorDate", body.MissingFields);
    }

    // Phase 3, mini-phase C: catalogId fills in whatever the request itself didn't send (spec 10.4).

    [Fact]
    public async Task Create_FillsDefaultsFromTheCatalog_WhenCatalogIdIsGiven()
    {
        // "seguro-hogar": Insurance, 1 Year, Fixed, 1-month notice, #50BEAA/home — and no
        // explicit name/kind/interval/notice/color/icon in the request at all.
        var request = new RecurringExpenseCreateRequest(CatalogId: "seguro-hogar", Amount: 286.00m, AnchorDate: new DateOnly(2026, 1, 15));

        var response = await _client.PostAsJsonAsync("/api/expenses", request);
        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal("Seguro de hogar", body.Name);
        Assert.Equal(ExpenseKind.Insurance, body.Kind);
        Assert.Equal(1, body.IntervalCount);
        Assert.Equal(IntervalUnit.Year, body.IntervalUnit);
        Assert.Equal(AmountMode.Fixed, body.AmountMode);
        Assert.Equal(1, body.NoticeAmount);
        Assert.Equal(NoticeUnit.Month, body.NoticeUnit);
        Assert.Equal("#50BEAA", body.AccentColor);
        Assert.Equal("home", body.Icon);
    }

    [Fact]
    public async Task Create_PrefersExplicitFields_OverCatalogDefaults()
    {
        // "netflix" defaults to Subscription/Month — explicitly asking for Utility/Year
        // must win over whatever the catalog item would have filled in.
        var request = new RecurringExpenseCreateRequest(
            "Mi Netflix", ExpenseKind.Utility, CatalogId: "netflix", IntervalUnit: IntervalUnit.Year, Amount: 9.99m);

        var response = await _client.PostAsJsonAsync("/api/expenses", request);
        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal("Mi Netflix", body.Name);
        Assert.Equal(ExpenseKind.Utility, body.Kind);
        Assert.Equal(IntervalUnit.Year, body.IntervalUnit);
    }

    [Fact]
    public async Task Create_IgnoresAnUnknownCatalogId()
    {
        var request = NewRequest() with { CatalogId = "does-not-exist" };

        var response = await _client.PostAsJsonAsync("/api/expenses", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_Returns400_WhenNameIsMissingEntirely_AndThereIsNoCatalogId()
    {
        var response = await _client.PostAsJsonAsync("/api/expenses", new RecurringExpenseCreateRequest(Amount: 9.99m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Preview_AlsoFillsDefaultsFromTheCatalog()
    {
        var request = new RecurringExpenseCreateRequest(CatalogId: "seguro-hogar", Amount: 286.00m, AnchorDate: new DateOnly(2026, 1, 15));

        var response = await _client.PostAsJsonAsync("/api/expenses/preview", request);
        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal("Seguro de hogar", body.Name);
        Assert.Equal(ExpenseKind.Insurance, body.Kind);
    }

    [Fact]
    public async Task GetById_ReturnsTheExpense_WithEmptyChargesAndPriceHistory()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        var response = await _client.GetAsync($"/api/expenses/{createdBody!.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var detail = await response.Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>(JsonOptions);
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
        var createdBody = await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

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
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions))!;

        var request = UpdateRequestFor(createdBody, amount: 9.99m) with { Name = "Netflix renombrado" };
        var response = await _client.PutAsJsonAsync($"/api/expenses/{createdBody.Id}", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);
        Assert.Equal("Netflix renombrado", updated!.Name);

        var detail = await (await _client.GetAsync($"/api/expenses/{createdBody.Id}")).Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>(JsonOptions);
        Assert.Empty(detail!.PriceHistory);
    }

    [Fact]
    public async Task Update_CreatesPriceHistory_WhenAmountChangesOnAFixedExpense()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest(amount: 9.99m));
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions))!;

        var request = UpdateRequestFor(createdBody, amount: 14.99m);
        var response = await _client.PutAsJsonAsync($"/api/expenses/{createdBody.Id}", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);
        Assert.Equal(14.99m, updated!.Amount);

        var detail = await (await _client.GetAsync($"/api/expenses/{createdBody.Id}")).Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>(JsonOptions);
        var priceHistory = Assert.Single(detail!.PriceHistory);
        Assert.Equal(9.99m, priceHistory.OldPrice);
        Assert.Equal(14.99m, priceHistory.NewPrice);
    }

    [Fact]
    public async Task Update_CompletesAnIncompleteAmount_WithoutCreatingPriceHistory()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest(amount: null));
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions))!;

        var request = UpdateRequestFor(createdBody, amount: 9.99m);
        var response = await _client.PutAsJsonAsync($"/api/expenses/{createdBody.Id}", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var detail = await (await _client.GetAsync($"/api/expenses/{createdBody.Id}")).Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>(JsonOptions);
        Assert.Equal(9.99m, detail!.Amount);
        Assert.Empty(detail.PriceHistory);
    }

    [Fact]
    public async Task Update_Returns404_WhenTheExpenseDoesNotExist()
    {
        var request = NewRequest();
        var updateRequest = new RecurringExpenseUpdateRequest(
            request.Name!, request.Kind!.Value, request.Description, request.IntervalCount ?? 1, request.IntervalUnit ?? IntervalUnit.Month,
            null, null, null, null, request.Amount, null, null, null, null, null, null, null, true, true,
            "#123456", "wifi", null);

        var response = await _client.PutAsJsonAsync("/api/expenses/999999", updateRequest);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_Returns200_WithTheNewStatus()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions))!;

        var response = await _client.PostAsJsonAsync(
            $"/api/expenses/{createdBody.Id}/status", new ChangeExpenseStatusRequest(ExpenseStatus.Paused));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);
        Assert.Equal(ExpenseStatus.Paused, updated!.Status);
    }

    [Fact]
    public async Task ChangeStatus_Returns400_WhenTheNewStatusEqualsTheCurrentOne()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions))!;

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
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions))!;

        var request = new RegisterChargeRequest(new DateOnly(2026, 11, 26), 61.40m);
        var response = await _client.PostAsJsonAsync($"/api/expenses/{createdBody.Id}/charges", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var charge = await response.Content.ReadFromJsonAsync<ChargeRecordResponse>(JsonOptions);
        Assert.Equal(ChargeSource.Manual, charge!.Source);
        Assert.Equal(61.40m, charge.Amount);

        var detail = await (await _client.GetAsync($"/api/expenses/{createdBody.Id}")).Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>(JsonOptions);
        var detailCharge = Assert.Single(detail!.Charges);
        Assert.Equal(charge.Id, detailCharge.Id);
    }

    [Fact]
    public async Task RegisterCharge_Returns400_WhenAmountIsNotPositive()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions))!;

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
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions))!;

        var chargeResponse = await _client.PostAsJsonAsync(
            $"/api/expenses/{createdBody.Id}/charges", new RegisterChargeRequest(new DateOnly(2026, 11, 26), 9.99m));
        var charge = (await chargeResponse.Content.ReadFromJsonAsync<ChargeRecordResponse>(JsonOptions))!;

        var deleteResponse = await _client.DeleteAsync($"/api/expenses/{createdBody.Id}/charges/{charge.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var detail = await (await _client.GetAsync($"/api/expenses/{createdBody.Id}")).Content.ReadFromJsonAsync<RecurringExpenseDetailResponse>(JsonOptions);
        Assert.Empty(detail!.Charges);
    }

    [Fact]
    public async Task DeleteCharge_Returns404_WhenTheChargeDoesNotExist()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest());
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions))!;

        var response = await _client.DeleteAsync($"/api/expenses/{createdBody.Id}/charges/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // Phase 2, mini-phase E: the calculated fields (spec 7.1) on every response, computed
    // against WebApiFactory.Today — the fixed "now" the test server's TimeProvider returns.

    [Fact]
    public async Task Create_ReturnsCalculatedFields_ForACompleteActiveExpense()
    {
        var request = NewRequest(amount: 9.99m) with { AnchorDate = WebApiFactory.Today };

        var response = await _client.PostAsJsonAsync("/api/expenses", request);
        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        Assert.NotNull(body);
        Assert.Equal(WebApiFactory.Today, body.NextChargeDate);
        Assert.Equal(0, body.DaysUntilNextCharge);
        Assert.Equal(9.99m, body.NextChargeAmount);
        Assert.False(body.IsEstimate);
        Assert.Equal(12m, body.ChargesPerYear);
        Assert.Equal(119.88m, body.AnnualCost); // 9.99 x 12
        Assert.Equal(9.99m, body.MonthlyEquivalent);
        Assert.False(body.InTrial);
        Assert.Null(body.CancellationDeadline);
        Assert.Null(body.PriceChange);
        Assert.Equal(0m, body.TotalPaid);
        Assert.Empty(body.UpcomingEvents);
    }

    [Fact]
    public async Task Create_ReturnsZeroedCalculatedFields_WhenIncomplete()
    {
        var request = NewRequest(); // no AnchorDate -> incomplete

        var response = await _client.PostAsJsonAsync("/api/expenses", request);
        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        Assert.NotNull(body);
        Assert.Null(body.NextChargeDate);
        Assert.Null(body.CycleProgress);
        Assert.Equal(0m, body.ChargesPerYear); // ExpenseCost.Zero, not null (spec 5.3)
        Assert.Equal(0m, body.AnnualCost);
        Assert.Equal(0m, body.NextChargeAmount);
    }

    [Fact]
    public async Task Create_ReturnsCancellationDeadlineAndUpcomingEvent_WhenANoticePeriodIsSet()
    {
        var request = NewRequest(amount: 9.99m) with
        {
            AnchorDate = WebApiFactory.Today,
            NoticeAmount = 1,
            NoticeUnit = NoticeUnit.Day,
        };

        var response = await _client.PostAsJsonAsync("/api/expenses", request);
        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        Assert.NotNull(body);
        Assert.NotNull(body.CancellationDeadline);
        Assert.True(body.CancellationDeadline.Date >= WebApiFactory.Today);
        var upcomingEvent = Assert.Single(body.UpcomingEvents);
        Assert.Equal(UpcomingEventType.CancellationDeadline, upcomingEvent.Type);
    }

    [Fact]
    public async Task RegisterCharge_UpdatesTotalPaid()
    {
        var created = await _client.PostAsJsonAsync("/api/expenses", NewRequest(amount: 9.99m) with { AnchorDate = WebApiFactory.Today });
        var createdBody = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions))!;

        await _client.PostAsJsonAsync($"/api/expenses/{createdBody.Id}/charges", new RegisterChargeRequest(WebApiFactory.Today, 9.99m));

        var detail = await _client.GetFromJsonAsync<RecurringExpenseDetailResponse>($"/api/expenses/{createdBody.Id}", JsonOptions);
        Assert.Equal(9.99m, detail!.TotalPaid);
        Assert.Single(detail.PriceHistorySeries);
    }

    [Fact]
    public async Task Get_OrdersByNextChargeDate_WithIncompleteLast()
    {
        var farCode = Guid.NewGuid();
        var farName = $"Far-{farCode}";
        var nearName = $"Near-{farCode}";
        var incompleteName = $"Incomplete-{farCode}";

        await _client.PostAsJsonAsync("/api/expenses", NewRequest(name: nearName) with { AnchorDate = WebApiFactory.Today.AddDays(5) });
        await _client.PostAsJsonAsync("/api/expenses", NewRequest(name: farName) with { AnchorDate = WebApiFactory.Today.AddDays(10) });
        await _client.PostAsJsonAsync("/api/expenses", NewRequest(name: incompleteName));

        var all = (await _client.GetFromJsonAsync<List<RecurringExpenseResponse>>("/api/expenses?status=all", JsonOptions))!;
        var ours = all.Where(expense => expense.Name == nearName || expense.Name == farName || expense.Name == incompleteName).ToList();

        Assert.Equal([nearName, farName, incompleteName], ours.Select(expense => expense.Name));
    }

    [Fact]
    public async Task Preview_ReturnsCalculatedFields_WithoutPersisting()
    {
        var name = $"Preview-{Guid.NewGuid()}";
        var request = NewRequest(name: name, amount: 9.99m) with { AnchorDate = WebApiFactory.Today };

        var response = await _client.PostAsJsonAsync("/api/expenses/preview", request);
        var body = await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal(0, body.Id);
        Assert.Equal(WebApiFactory.Today, body.NextChargeDate);
        Assert.Equal(9.99m, body.NextChargeAmount);

        var all = (await _client.GetFromJsonAsync<List<RecurringExpenseResponse>>("/api/expenses?status=all", JsonOptions))!;
        Assert.DoesNotContain(all, expense => expense.Name == name);
    }
}

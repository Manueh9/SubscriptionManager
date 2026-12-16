// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using SubscriptionManager.API.DTO;

namespace SubscriptionManager.API.Tests;

// A fresh WebApiFactory (and database) per test, not a shared IClassFixture<WebApiFactory>
// like the other endpoint tests use — AppSettings is a true singleton row, so there's no
// per-test unique name/id to isolate against like RecurringExpense's Guid-suffixed names.
// Sharing one database across these tests would make "defaults on first use" order-dependent
// on whatever an earlier test already wrote to that same one row.
public class SettingsEndpointsTests : IDisposable
{
    private readonly WebApiFactory _factory = new();
    private readonly HttpClient _client;

    public SettingsEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Get_Returns200_WithDefaultSettings_OnFirstUse()
    {
        // No migration ever ran against this database (WebApiFactory uses EnsureCreated()),
        // so this is also exercising the get-or-create path, not just a plain read.
        var response = await _client.GetAsync("/api/settings");
        var body = await response.Content.ReadFromJsonAsync<AppSettingsResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Null(body.PaydayDay);
        Assert.Equal(12, body.PaymentsPerYear);
        Assert.False(body.IsDemo);
    }

    [Fact]
    public async Task Put_Returns200_WithTheUpdatedSettings()
    {
        await _client.GetAsync("/api/settings"); // ensure the row exists first

        var request = new AppSettingsUpdateRequest(PaydayDay: 25, PaymentsPerYear: 14, ExtraPayMonths: (1 << 5) | (1 << 11), ReminderDaysBefore: 3, ReminderHour: 20);
        var response = await _client.PutAsJsonAsync("/api/settings", request);
        var body = await response.Content.ReadFromJsonAsync<AppSettingsResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(body);
        Assert.Equal(25, body.PaydayDay);
        Assert.Equal(14, body.PaymentsPerYear);
        Assert.Equal(3, body.ReminderDaysBefore);
        Assert.Equal(20, body.ReminderHour);

        var getResponse = await _client.GetFromJsonAsync<AppSettingsResponse>("/api/settings");
        Assert.Equal(25, getResponse!.PaydayDay);
    }

    [Fact]
    public async Task Put_Returns400_WhenPaymentsPerYearIsNotTwelveOrFourteen()
    {
        var request = new AppSettingsUpdateRequest(PaydayDay: null, PaymentsPerYear: 13, ExtraPayMonths: 0, ReminderDaysBefore: 7, ReminderHour: 9);

        var response = await _client.PutAsJsonAsync("/api/settings", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_Returns400_WhenFourteenPaymentsDoNotHaveExactlyTwoExtraPayMonths()
    {
        var request = new AppSettingsUpdateRequest(PaydayDay: null, PaymentsPerYear: 14, ExtraPayMonths: 1 << 5, ReminderDaysBefore: 7, ReminderHour: 9);

        var response = await _client.PutAsJsonAsync("/api/settings", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_DoesNotChangeIsDemo()
    {
        await _client.GetAsync("/api/settings");

        var request = new AppSettingsUpdateRequest(PaydayDay: 1, PaymentsPerYear: 12, ExtraPayMonths: (1 << 5) | (1 << 11), ReminderDaysBefore: 7, ReminderHour: 9);
        var response = await _client.PutAsJsonAsync("/api/settings", request);
        var body = await response.Content.ReadFromJsonAsync<AppSettingsResponse>();

        Assert.False(body!.IsDemo);
    }
}

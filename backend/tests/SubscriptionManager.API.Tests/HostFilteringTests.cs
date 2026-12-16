// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// HTTP-level regression test for the <c>AllowedHosts</c> configuration — confirms a
/// request with an unrecognized <c>Host</c> header is rejected before it ever reaches a
/// controller, which is what guards against DNS-rebinding attacks from a browser tab.
/// </summary>
public class HostFilteringTests
{
    [Fact]
    public async Task Request_WithDisallowedHost_Returns400()
    {
        using var factory = new WebApiFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Categories");
        request.Headers.Host = "evil.example";

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Request_WithAllowedHost_IsNotRejectedByHostFiltering()
    {
        using var factory = new WebApiFactory();
        using var client = factory.CreateClient();

        // Phase 1 (in progress) has no controllers right now — Subscription/Category's were
        // removed, RecurringExpense's don't exist yet. So this only asserts what this test is
        // actually about: host filtering lets the request through. A 404 here means exactly
        // that (no matching route, but past the host check); only a 400 would mean it didn't.
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/Categories");
        request.Headers.Host = "localhost";

        var response = await client.SendAsync(request);

        Assert.NotEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

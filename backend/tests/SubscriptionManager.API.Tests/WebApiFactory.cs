// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Boots the real API pipeline (controllers, exception handler, etc.) against a
/// dedicated in-memory SQLite database instead of the configured file-based one.
/// </summary>
public class WebApiFactory : WebApplicationFactory<Program>
{
    // Pinned so tests of the calculated fields (nextChargeDate, cancellationDeadline...) can
    // build expenses relative to a known "today" instead of the real, ever-moving clock.
    public static readonly DateOnly Today = new(2026, 6, 15);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected override IHost CreateHost(IHostBuilder builder)
    {
        _connection.Open();

        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<SubscriptionManagerDbContext>>();
            services.AddDbContext<SubscriptionManagerDbContext>(options => options.UseSqlite(_connection));

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTimeOffset(Today.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)));
        });

        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SubscriptionManagerDbContext>().Database.EnsureCreated();

        return host;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _connection.Dispose();
    }
}

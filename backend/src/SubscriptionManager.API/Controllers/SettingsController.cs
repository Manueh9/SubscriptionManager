// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Controllers;

/// <summary>Manages the single <see cref="AppSettings"/> row (spec 4.7, 7.2).</summary>
[ApiController]
[Route("api/settings")]
public class SettingsController(SubscriptionManagerDbContext dbContext) : ControllerBase
{
    /// <returns>200 with the current settings.</returns>
    [HttpGet]
    public async Task<ActionResult<AppSettingsResponse>> Get() => Ok(ToResponse(await GetOrCreateSettingsAsync()));

    /// <returns>200 with the updated settings, or 400 if a domain rule rejects it.</returns>
    [HttpPut]
    public async Task<ActionResult<AppSettingsResponse>> Update(AppSettingsUpdateRequest request)
    {
        var settings = await GetOrCreateSettingsAsync();

        settings.UpdateSettings(request.PaydayDay, request.PaymentsPerYear, request.ExtraPayMonths, request.ReminderDaysBefore, request.ReminderHour);
        await dbContext.SaveChangesAsync();

        return Ok(ToResponse(settings));
    }

    // There's always supposed to be exactly one row, seeded by the Phase 1 migration — but a
    // database created via EnsureCreated() (every test, see WebApiFactory.cs) skips migrations
    // entirely, and with it that seed insert. Creating one on first use here, with the domain's
    // own defaults, means this endpoint works regardless of how the database came to exist.
    private async Task<AppSettings> GetOrCreateSettingsAsync()
    {
        var settings = await dbContext.AppSettings.FirstOrDefaultAsync();

        if (settings is null)
        {
            settings = new AppSettings();
            dbContext.AppSettings.Add(settings);
            await dbContext.SaveChangesAsync();
        }

        return settings;
    }

    private static AppSettingsResponse ToResponse(AppSettings settings) => new(
        settings.PaydayDay, settings.PaymentsPerYear, settings.ExtraPayMonths, settings.ReminderDaysBefore, settings.ReminderHour, settings.IsDemo);
}

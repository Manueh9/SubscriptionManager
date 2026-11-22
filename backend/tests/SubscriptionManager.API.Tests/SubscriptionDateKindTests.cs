// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests — no HTTP, no database. Regression test for a real inconsistency found
/// while exercising the full HTTP flow: a subscription's StartDate/EndDate come from the
/// JSON request body, which System.Text.Json deserializes as Kind=Unspecified when the
/// input has no "Z"/offset — unlike CreatedAt/UpdatedAt (always DateTime.UtcNow), so they
/// serialized without a trailing "Z" until the entity was reloaded from the database (where
/// <see cref="SubscriptionManager.API.Infrastructure.Persistence.UtcDateTimeConverter"/>
/// normalizes it). This closes that gap at construction time instead.
/// </summary>
public class SubscriptionDateKindTests
{
    [Fact]
    public void Constructor_NormalizesStartDateToUtc_WhenGivenUnspecifiedKind()
    {
        var category = new Category("Test");
        var unspecified = new DateTime(2026, 11, 21, 0, 0, 0, DateTimeKind.Unspecified);

        var subscription = new Subscription("Name", "Description", 9.99m, BillingCycle.Monthly, unspecified, category);

        Assert.Equal(DateTimeKind.Utc, subscription.StartDate.Kind);
    }

    [Fact]
    public void UpdateDetails_NormalizesStartDateAndEndDateToUtc_WhenGivenUnspecifiedKind()
    {
        var category = new Category("Test");
        var subscription = new Subscription("Name", "Description", 9.99m, BillingCycle.Monthly, DateTime.UtcNow, category);

        var unspecifiedStart = new DateTime(2026, 11, 21, 0, 0, 0, DateTimeKind.Unspecified);
        var unspecifiedEnd = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);

        subscription.UpdateDetails("Name", "Description", BillingCycle.Monthly, unspecifiedStart, unspecifiedEnd, category);

        Assert.Equal(DateTimeKind.Utc, subscription.StartDate.Kind);
        Assert.Equal(DateTimeKind.Utc, subscription.EndDate!.Value.Kind);
    }

    [Fact]
    public void UpdateDetails_LeavesEndDateNull_WhenNotProvided()
    {
        var category = new Category("Test");
        var subscription = new Subscription("Name", "Description", 9.99m, BillingCycle.Monthly, DateTime.UtcNow, category);

        subscription.UpdateDetails("Name", "Description", BillingCycle.Monthly, DateTime.UtcNow, null, category);

        Assert.Null(subscription.EndDate);
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Pure unit tests of the two EF Core value converters — no DbContext, no database.
/// Regression test for a real inconsistency found while exercising the full HTTP flow:
/// a freshly-assigned DateTime.UtcNow (Kind=Utc) serializes with a trailing "Z", while the
/// exact same kind of value, once round-tripped through SQLite and reloaded by EF Core
/// (which always comes back as Kind=Unspecified), serialized without one.
/// </summary>
public class UtcDateTimeConvertersTests
{
    [Fact]
    public void UtcDateTimeConverter_MarksTheValueAsUtc_WhenReadingFromTheDatabase()
    {
        var converter = new UtcDateTimeConverter();
        var unspecified = new DateTime(2026, 11, 21, 9, 0, 0, DateTimeKind.Unspecified);

        var result = (DateTime)converter.ConvertFromProvider(unspecified)!;

        Assert.Equal(DateTimeKind.Utc, result.Kind);
        Assert.Equal(unspecified, result, TimeSpan.Zero);
    }

    [Fact]
    public void UtcNullableDateTimeConverter_MarksTheValueAsUtc_WhenReadingFromTheDatabase()
    {
        var converter = new UtcNullableDateTimeConverter();
        DateTime? unspecified = new DateTime(2026, 11, 21, 9, 0, 0, DateTimeKind.Unspecified);

        var result = (DateTime?)converter.ConvertFromProvider(unspecified);

        Assert.Equal(DateTimeKind.Utc, result!.Value.Kind);
    }

    [Fact]
    public void UtcNullableDateTimeConverter_LeavesNull_AsNull()
    {
        var converter = new UtcNullableDateTimeConverter();

        var result = converter.ConvertFromProvider(null);

        Assert.Null(result);
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace SubscriptionManager.API.Infrastructure.Persistence;

/// <summary>
/// SQLite has no concept of a time zone, so EF Core loses <see cref="DateTimeKind"/> on
/// every value it reads back — it always comes back as <see cref="DateTimeKind.Unspecified"/>,
/// even though every <see cref="DateTime"/> this project ever writes is already UTC
/// (<see cref="DateTime.UtcNow"/>). Without this, the exact same timestamp serializes with
/// a trailing "Z" when freshly assigned in memory this request, but without one once
/// reloaded from the database — these converters force every value read back through
/// <see cref="SubscriptionManagerDbContext"/> to come back as <see cref="DateTimeKind.Utc"/>.
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    convertToProviderExpression: v => v,
    convertFromProviderExpression: v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

/// <summary>
/// Same as <see cref="UtcDateTimeConverter"/>, for the nullable columns (e.g. <c>EndDate</c>).
/// </summary>
public sealed class UtcNullableDateTimeConverter() : ValueConverter<DateTime?, DateTime?>(
    convertToProviderExpression: v => v,
    convertFromProviderExpression: v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Tests;

/// <summary>
/// Tests <see cref="SubscriptionManagerDbContextExtensions.TrySaveChangesAsync"/> against a real
/// SQLite database rather than a crafted exception, so it also confirms that SQLite genuinely
/// reports these violations as SQLITE_CONSTRAINT — the assumption the helper relies on.
///
/// Uses <see cref="ImportProfile"/>'s unique HeaderSignature for the constraint-violation case —
/// Phase 1's model has no NOCASE-collation unique index, and no ON DELETE RESTRICT relationship
/// (RecurringExpense.Name is deliberately not unique, and ChargeRecord → RecurringExpense is
/// Cascade), so those two specific scenarios that the old Category/Subscription model exercised
/// have no equivalent here anymore.
/// </summary>
public class TrySaveChangesTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public TrySaveChangesTests()
    {
        _connection.Open();

        using var dbContext = NewDbContext();
        dbContext.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    // A fresh context per logical operation, sharing one in-memory database. This mirrors the
    // real per-request DbContext lifetime: a controller only loads what it needs, so EF's
    // change tracker doesn't pre-empt constraints that the database itself should enforce.
    private SubscriptionManagerDbContext NewDbContext() =>
        new(new DbContextOptionsBuilder<SubscriptionManagerDbContext>().UseSqlite(_connection).Options);

    private const string HeaderSignature = "3856a5a9a9a25ddfc21023e841b74b5cfc48fc2f100b97175244bc03b5e89409";

    private async Task SeedImportProfileAsync()
    {
        await using var dbContext = NewDbContext();
        dbContext.ImportProfiles.Add(new ImportProfile(HeaderSignature, dateColumn: 0, conceptColumn: 1, amountColumn: 2));
        await dbContext.SaveChangesAsync();
    }

    [Fact]
    public async Task TrySaveChangesAsync_ReturnsTrue_WhenThereIsNothingToSave()
    {
        await using var dbContext = NewDbContext();

        Assert.True(await dbContext.TrySaveChangesAsync());
    }

    [Fact]
    public async Task TrySaveChangesAsync_ReturnsTrue_OnASuccessfulSave()
    {
        await using var dbContext = NewDbContext();
        dbContext.ImportProfiles.Add(new ImportProfile(HeaderSignature, dateColumn: 0, conceptColumn: 1, amountColumn: 2));

        Assert.True(await dbContext.TrySaveChangesAsync());
    }

    [Fact]
    public async Task TrySaveChangesAsync_ReturnsFalse_OnADuplicateHeaderSignature()
    {
        await SeedImportProfileAsync();

        await using var dbContext = NewDbContext();
        dbContext.ImportProfiles.Add(new ImportProfile(HeaderSignature, dateColumn: 3, conceptColumn: 4, amountColumn: 5));

        Assert.False(await dbContext.TrySaveChangesAsync());
    }
}

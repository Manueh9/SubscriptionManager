// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Infrastructure.Persistence;

public class SubscriptionManagerDbContext(DbContextOptions<SubscriptionManagerDbContext> options) : DbContext(options)
{
    public DbSet<PriceHistory> PriceHistories => Set<PriceHistory>();

    public DbSet<RecurringExpense> RecurringExpenses => Set<RecurringExpense>();
    public DbSet<ChargeRecord> ChargeRecords => Set<ChargeRecord>();
    public DbSet<ImportProfile> ImportProfiles => Set<ImportProfile>();
    public DbSet<AppSettings> AppSettings => Set<AppSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SubscriptionManagerDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcNullableDateTimeConverter>();

        // Phase 1's new enums are stored as text, not as their numeric value (spec 4.2) —
        // unlike the old BillingCycle/SubscriptionStatus, which stayed numeric.
        configurationBuilder.Properties<ExpenseKind>().HaveConversion<string>();
        configurationBuilder.Properties<ExpenseStatus>().HaveConversion<string>();
        configurationBuilder.Properties<IntervalUnit>().HaveConversion<string>();
        configurationBuilder.Properties<AmountMode>().HaveConversion<string>();
        configurationBuilder.Properties<NoticeUnit>().HaveConversion<string>();
        configurationBuilder.Properties<NoticeUnit?>().HaveConversion<string>();
        configurationBuilder.Properties<ChargeSource>().HaveConversion<string>();
    }
}

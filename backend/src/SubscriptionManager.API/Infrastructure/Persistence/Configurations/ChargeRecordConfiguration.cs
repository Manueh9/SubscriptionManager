// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SubscriptionManager.API.Domain.Entities;

namespace SubscriptionManager.API.Infrastructure.Persistence.Configurations;

public class ChargeRecordConfiguration : IEntityTypeConfiguration<ChargeRecord>
{
    public void Configure(EntityTypeBuilder<ChargeRecord> builder)
    {
        builder.ToTable("ChargeRecords");

        builder.HasKey(charge => charge.Id);

        builder.Property(charge => charge.Amount).HasPrecision(10, 2);

        builder.Property(charge => charge.BankConcept)
            .HasMaxLength(200);

        builder.Property(charge => charge.DedupKey)
            .HasMaxLength(64);

        // SQLite treats every NULL as distinct in a unique index, so manual charges
        // (DedupKey always null) never collide with each other here — only reimporting
        // the same bank statement row twice for the same expense does (spec 4.4).
        builder.HasIndex(charge => new { charge.RecurringExpenseId, charge.DedupKey })
            .IsUnique();

        builder.HasOne(charge => charge.RecurringExpense)
            .WithMany()
            .HasForeignKey(charge => charge.RecurringExpenseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

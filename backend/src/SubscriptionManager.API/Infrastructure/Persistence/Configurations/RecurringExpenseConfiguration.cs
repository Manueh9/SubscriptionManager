// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SubscriptionManager.API.Domain.Entities;

namespace SubscriptionManager.API.Infrastructure.Persistence.Configurations;

public class RecurringExpenseConfiguration : IEntityTypeConfiguration<RecurringExpense>
{
    public void Configure(EntityTypeBuilder<RecurringExpense> builder)
    {
        builder.ToTable("RecurringExpenses");

        builder.HasKey(expense => expense.Id);

        // No unique index on Name on purpose — decided with Manuel (spec 4.3): more than one
        // RecurringExpense is allowed to share the same name.
        builder.Property(expense => expense.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(expense => expense.Description)
            .HasMaxLength(500);

        builder.Property(expense => expense.AccentColor)
            .IsRequired()
            .HasMaxLength(7);

        builder.Property(expense => expense.Icon)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(expense => expense.CatalogId)
            .HasMaxLength(50);

        builder.Property(expense => expense.Amount).HasPrecision(10, 2);
        builder.Property(expense => expense.AmountMin).HasPrecision(10, 2);
        builder.Property(expense => expense.AmountMax).HasPrecision(10, 2);
        builder.Property(expense => expense.EarlyCancellationFee).HasPrecision(10, 2);
        builder.Property(expense => expense.PriceAfterPromo).HasPrecision(10, 2);

        // Computed from the other properties, not stored (spec 4.3 — "incomplete" bookkeeping).
        builder.Ignore(expense => expense.IsIncomplete);
        builder.Ignore(expense => expense.MissingFields);
    }
}

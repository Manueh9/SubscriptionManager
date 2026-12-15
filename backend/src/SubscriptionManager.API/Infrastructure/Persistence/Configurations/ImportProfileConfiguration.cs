// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SubscriptionManager.API.Domain.Entities;

namespace SubscriptionManager.API.Infrastructure.Persistence.Configurations;

public class ImportProfileConfiguration : IEntityTypeConfiguration<ImportProfile>
{
    public void Configure(EntityTypeBuilder<ImportProfile> builder)
    {
        builder.ToTable("ImportProfiles");

        builder.HasKey(profile => profile.Id);

        builder.Property(profile => profile.HeaderSignature)
            .IsRequired()
            .HasMaxLength(64);

        builder.HasIndex(profile => profile.HeaderSignature)
            .IsUnique();
    }
}

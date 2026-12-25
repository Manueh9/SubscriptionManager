// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.EntityFrameworkCore;

namespace SubscriptionManager.API.Infrastructure.Persistence;

public static class SubscriptionManagerDbContextExtensions
{
    /// <summary>
    /// Saves changes, returning false instead of throwing when the save violates a database
    /// constraint — which happens when two concurrent requests both get past a controller's
    /// duplicate pre-check and the unique index catches the loser. Any other failure still
    /// propagates, so a transient error isn't mistaken for a duplicate.
    /// </summary>
    public static async Task<bool> TrySaveChangesAsync(this SubscriptionManagerDbContext dbContext)
    {
        try
        {
            await dbContext.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException exception) when (exception.IsConstraintViolation())
        {
            return false;
        }
    }

    /// <summary>
    /// Spec 11.4 (Fase 7, mini-fase C): "mientras dure la demo, todo lo que cree el usuario se
    /// marca tambien IsDemo" — every place that creates a RecurringExpense/ChargeRecord calls
    /// this once to know whether to tag what it's about to create. False when there's no
    /// AppSettings row yet (FirstOrDefaultAsync on an empty bool projection returns the type's
    /// own default, false — the same "not in demo mode" answer a real but disabled row would give).
    /// </summary>
    public static Task<bool> IsDemoActiveAsync(this SubscriptionManagerDbContext dbContext) =>
        dbContext.AppSettings.AsNoTracking().Select(settings => settings.IsDemo).FirstOrDefaultAsync();
}

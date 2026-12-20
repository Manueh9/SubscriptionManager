// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.Extensions.Caching.Memory;

namespace SubscriptionManager.API.Imports;

/// <summary>
/// Spec 9.9: import sessions live only in <see cref="IMemoryCache"/>, with a 30-minute
/// sliding expiration, and are never written to disk. <see cref="Get"/> is what makes the
/// expiration "sliding" — <see cref="IMemoryCache"/> resets an entry's countdown on every
/// read, so simply calling it on each request keeps an active session alive without this
/// store needing to track or reset anything itself.
/// </summary>
public class ImportSessionStore(IMemoryCache cache)
{
    private static readonly TimeSpan SlidingExpiration = TimeSpan.FromMinutes(30);

    public ImportSession Create()
    {
        var session = new ImportSession { Id = Guid.NewGuid().ToString("n") };
        cache.Set(CacheKey(session.Id), session, SlidingExpiration);

        return session;
    }

    /// <summary>Null if the session never existed or has expired — spec 9.9's "si caduca, la API devuelve 404" is the caller's job, not this store's.</summary>
    public ImportSession? Get(string id) => cache.Get<ImportSession>(CacheKey(id));

    public void Remove(string id) => cache.Remove(CacheKey(id));

    private static string CacheKey(string id) => $"import-session:{id}";
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.Extensions.Caching.Memory;
using SubscriptionManager.API.Imports;

namespace SubscriptionManager.API.Tests;

/// <summary>Tests of <see cref="ImportSessionStore"/> (spec 9.9) against a real <see cref="MemoryCache"/> — no mocking needed for something this small.</summary>
public class ImportSessionStoreTests
{
    private static ImportSessionStore NewStore() => new(new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public void Create_ReturnsANewSessionWithAUniqueId()
    {
        var store = NewStore();

        var first = store.Create();
        var second = store.Create();

        Assert.NotEqual(first.Id, second.Id);
        Assert.Empty(first.Files);
    }

    [Fact]
    public void Get_ReturnsTheSameSessionInstance_ThatWasCreated()
    {
        var store = NewStore();
        var session = store.Create();

        var fetched = store.Get(session.Id);

        Assert.Same(session, fetched);
    }

    [Fact]
    public void Get_ReturnsNull_ForAnUnknownId()
    {
        var store = NewStore();

        Assert.Null(store.Get("does-not-exist"));
    }

    [Fact]
    public void MutatingTheFetchedSessionsFiles_PersistsWithoutAnExplicitSave()
    {
        var store = NewStore();
        var session = store.Create();

        store.Get(session.Id)!.Files.Add(new ImportedFile { Id = "f1", FileName = "extracto.csv", Content = [], Analysis = null! });

        Assert.Single(store.Get(session.Id)!.Files);
    }

    [Fact]
    public void Remove_MakesTheSessionUnreachable()
    {
        var store = NewStore();
        var session = store.Create();

        store.Remove(session.Id);

        Assert.Null(store.Get(session.Id));
    }
}

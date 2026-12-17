// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SubscriptionManager.API.Catalog;

namespace SubscriptionManager.API.Tests;

public class CatalogEndpointsTests : IClassFixture<WebApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly HttpClient _client;

    public CatalogEndpointsTests(WebApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Get_Returns200_WithEveryItem_WhenThereIsNoQuery()
    {
        var items = await _client.GetFromJsonAsync<List<CatalogItem>>("/api/catalog", JsonOptions);

        Assert.NotNull(items);
        Assert.Equal(33, items.Count);
    }

    [Fact]
    public async Task Get_Returns200_FilteredByQuery()
    {
        var items = await _client.GetFromJsonAsync<List<CatalogItem>>("/api/catalog?q=netflix", JsonOptions);

        Assert.NotNull(items);
        var item = Assert.Single(items);
        Assert.Equal("netflix", item.Id);
    }

    [Fact]
    public async Task GetById_Returns200_WithTheItem()
    {
        var response = await _client.GetAsync("/api/catalog/netflix");
        var item = await response.Content.ReadFromJsonAsync<CatalogItem>(JsonOptions);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(item);
        Assert.Equal("Netflix", item.Name);
    }

    [Fact]
    public async Task GetById_Returns404_WhenNoItemHasThatId()
    {
        var response = await _client.GetAsync("/api/catalog/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

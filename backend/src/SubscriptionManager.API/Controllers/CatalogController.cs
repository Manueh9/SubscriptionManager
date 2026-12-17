// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.AspNetCore.Mvc;
using SubscriptionManager.API.Catalog;

namespace SubscriptionManager.API.Controllers;

/// <summary>The embedded service catalog (spec 10, 7.3). Read-only — nothing here ever touches the database.</summary>
[ApiController]
[Route("api/catalog")]
public class CatalogController(CatalogService catalogService) : ControllerBase
{
    /// <param name="q">Matched against each item's name and aliases, ignoring case/accents. Omit to get every item.</param>
    /// <returns>200 with up to 10 matches (unlimited without <paramref name="q"/>).</returns>
    [HttpGet]
    public ActionResult<IEnumerable<CatalogItem>> Get([FromQuery] string? q) => Ok(catalogService.Search(q));

    /// <returns>200 with the item, or 404 if no item has that id.</returns>
    [HttpGet("{id}")]
    public ActionResult<CatalogItem> GetById(string id)
    {
        var item = catalogService.FindById(id);

        return item is null ? NotFound() : Ok(item);
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SubscriptionManager.API.Catalog;

/// <summary>
/// Loads the embedded catalog.es.json resource once (spec 10.1: "cargado una vez al
/// arrancar") and keeps it in memory — registered as a singleton in Program.cs. Read-only,
/// never touches the database.
/// </summary>
public sealed class CatalogService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public CatalogDocument Document { get; }

    public CatalogService() => Document = Load();

    private static CatalogDocument Load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames().SingleOrDefault(name => name.EndsWith("catalog.es.json", StringComparison.Ordinal))
            ?? throw new InvalidOperationException("No se encontró el recurso embebido del catálogo (catalog.es.json).");

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();

        return JsonSerializer.Deserialize<CatalogDocument>(json, JsonOptions)
            ?? throw new InvalidOperationException("El catálogo embebido no contiene un JSON válido.");
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Globalization;
using System.Reflection;
using System.Text;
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
    private const int MaxSearchResults = 10;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public CatalogDocument Document { get; }

    public CatalogService() => Document = Load();

    // Internal: only the test project (see InternalsVisibleTo) needs to exercise Search
    // against a document it controls — the real catalog.es.json happens to have no alias
    // filled in on any item, so alias matching and the 10-result cap couldn't be tested
    // against it otherwise.
    internal CatalogService(CatalogDocument document) => Document = document;

    /// <summary>
    /// Spec 7.3 — items whose name or an alias contains <paramref name="query"/>, ignoring
    /// case and accents, capped at 10. A null/blank/whitespace-only query returns every
    /// item instead, uncapped ("sin q, devuelve todo").
    /// </summary>
    public IReadOnlyList<CatalogItem> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Document.Items;
        }

        var normalizedQuery = Normalize(query);

        return Document.Items
            .Where(item => Normalize(item.Name).Contains(normalizedQuery) || item.Aliases.Any(alias => Normalize(alias).Contains(normalizedQuery)))
            .Take(MaxSearchResults)
            .ToList();
    }

    public CatalogItem? FindById(string id) => Document.Items.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));

    // Uppercase, with diacritics stripped — the same normalization spec 10.1 describes for
    // matching bank concepts against BankPatterns ("se comparan con el concepto
    // normalizado, mayúsculas, sin tildes"), reused here for the exact same reason: "sin
    // distinguir mayúsculas ni tildes" (spec 7.3). FormD decomposes an accented letter into
    // its base letter plus a separate combining mark, so dropping every NonSpacingMark
    // leaves just the base letters.
    private static string Normalize(string value) =>
        string.Concat(value.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
            .ToUpperInvariant();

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

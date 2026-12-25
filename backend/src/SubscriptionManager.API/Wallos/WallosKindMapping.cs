// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Wallos;

/// <summary>Spec 11.2's "Tipo" rule (Fase 6, mini-fase C).</summary>
public static class WallosKindMapping
{
    /// <summary>
    /// "Si el nombre coincide con un elemento del catalogo, el suyo, con su color e icono" —
    /// an exact match (accents/case ignored, via the same <see cref="TextNormalization.Normalize"/>
    /// the bank importer uses) against the item's own name or one of its aliases, not a loose
    /// substring search like <see cref="CatalogService.Search"/> (tuned for a user typing a
    /// partial query, which would risk false positives here). <see cref="AccentColor"/>/
    /// <see cref="Icon"/> come back <c>null</c> on no match, left for <c>RecurringExpense</c>'s
    /// own <c>DefaultsByKind</c> fallback to fill in later — same as a manual catalog-less add.
    /// </summary>
    public static (ExpenseKind Kind, string? AccentColor, string? Icon, string? CatalogId) Resolve(string name, string? category, CatalogDocument catalog)
    {
        var normalizedName = TextNormalization.Normalize(name);

        var matchedItem = catalog.Items.FirstOrDefault(item =>
            TextNormalization.Normalize(item.Name) == normalizedName
            || item.Aliases.Any(alias => TextNormalization.Normalize(alias) == normalizedName));

        if (matchedItem is not null)
        {
            return (matchedItem.Kind, matchedItem.AccentColor, matchedItem.Icon, matchedItem.Id);
        }

        var kind = category?.Trim().ToLowerInvariant() switch
        {
            "insurance" or "seguro" => ExpenseKind.Insurance,
            "utilities" or "suministro" => ExpenseKind.Utility,
            "tax" => ExpenseKind.Tax,
            _ => ExpenseKind.Subscription
        };

        return (kind, null, null, null);
    }
}

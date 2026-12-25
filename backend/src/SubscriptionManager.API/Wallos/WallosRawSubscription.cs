// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.Json;

namespace SubscriptionManager.API.Wallos;

/// <summary>
/// Spec 11.2 (Fase 6, mini-fase C) — one Wallos subscription, read as plain text/flags from
/// whichever of the two export formats supplied each field, with no interpretation yet (no
/// amount parsed, no cycle resolved). <see cref="PaymentCycle"/> is format A's single combined
/// field; <see cref="Cycle"/>/<see cref="Frequency"/> are format B's pair — exactly one of the
/// two cycle shapes is ever populated for a given entry, never both.
/// </summary>
public sealed record WallosRawSubscription(
    string? Name,
    string? Price,
    string? Currency,
    string? PaymentCycle,
    string? Cycle,
    string? Frequency,
    string? NextPayment,
    string? State,
    string? Active,
    bool? Inactive,
    string? Notes,
    string? Url,
    string? Category);

/// <summary>
/// Spec 11.2's two JSON shapes: "formato A" (human-readable keys, e.g. <c>Name</c>,
/// <c>Payment Cycle</c>) and "formato B" (database-row keys, e.g. <c>name</c>, <c>cycle</c>,
/// <c>frequency</c>) — "claves sin distinguir mayúsculas", and the whole document can be a
/// bare array or an object wrapping one under <c>subscriptions</c>.
/// </summary>
public static class WallosJsonParsing
{
    /// <summary>Every subscription in the document, read as raw text — an unrecognized top-level shape (not an array, no <c>subscriptions</c> array) yields an empty list rather than throwing.</summary>
    public static IReadOnlyList<WallosRawSubscription> Parse(JsonElement root)
    {
        var items = root.ValueKind switch
        {
            JsonValueKind.Array => root,
            JsonValueKind.Object when TryGetProperty(root, "subscriptions", out var subscriptions) && subscriptions.ValueKind == JsonValueKind.Array => subscriptions,
            _ => default
        };

        return items.ValueKind != JsonValueKind.Array
            ? []
            : items.EnumerateArray().Select(ParseOne).ToList();
    }

    private static WallosRawSubscription ParseOne(JsonElement element) => new(
        Name: GetString(element, "Name", "name"),
        Price: GetString(element, "Price", "price"),
        Currency: GetString(element, "currency"),
        PaymentCycle: GetString(element, "Payment Cycle"),
        Cycle: GetString(element, "cycle"),
        Frequency: GetString(element, "frequency"),
        NextPayment: GetString(element, "Next Payment", "next_payment"),
        State: GetString(element, "State"),
        Active: GetString(element, "Active"),
        Inactive: GetBool(element, "inactive"),
        Notes: GetString(element, "Notes", "notes"),
        Url: GetString(element, "URL", "url"),
        Category: GetString(element, "Category", "category"));

    // System.Text.Json's own TryGetProperty is case-sensitive — Wallos-derived tools don't
    // agree on casing at all, so every lookup here walks the object by hand instead.
    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    /// <summary>Tries each candidate key in turn (format A's name, then format B's) — whichever the document actually has.</summary>
    private static string? GetString(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGetProperty(element, name, out var value) || value.ValueKind == JsonValueKind.Null)
            {
                continue;
            }

            var text = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => null
            };

            if (text is not null)
            {
                return text;
            }
        }

        return null;
    }

    private static bool? GetBool(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGetProperty(element, name, out var value))
            {
                continue;
            }

            switch (value.ValueKind)
            {
                case JsonValueKind.True:
                    return true;
                case JsonValueKind.False:
                    return false;
                case JsonValueKind.String when bool.TryParse(value.GetString(), out var parsed):
                    return parsed;
            }
        }

        return null;
    }
}

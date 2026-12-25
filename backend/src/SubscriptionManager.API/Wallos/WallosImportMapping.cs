// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.Json;
using SubscriptionManager.API.Catalog;

namespace SubscriptionManager.API.Wallos;

/// <summary>Spec 11.2 (Fase 6, mini-fase C) — ties every other rule in this folder together, one <see cref="WallosRawSubscription"/> at a time.</summary>
public static class WallosImportMapping
{
    /// <summary>The whole pipeline: raw JSON in, mapped candidates out. What mini-fase D's preview endpoint calls directly.</summary>
    public static IReadOnlyList<WallosImportCandidate> ParseAndMap(JsonElement root, CatalogDocument catalog) =>
        WallosJsonParsing.Parse(root).Select(raw => Map(raw, catalog)).ToList();

    public static WallosImportCandidate Map(WallosRawSubscription raw, CatalogDocument catalog)
    {
        var warnings = new List<string>();

        var (amount, amountWarning) = WallosAmountMapping.Resolve(raw.Price, raw.Currency);
        if (amountWarning is not null)
        {
            warnings.Add(amountWarning);
        }

        var (intervalCount, intervalUnit, cycleWarning) = WallosCycleMapping.Resolve(raw.PaymentCycle, raw.Cycle, raw.Frequency);
        if (cycleWarning is not null)
        {
            warnings.Add(cycleWarning);
        }

        var name = raw.Name ?? "";
        var anchorDate = WallosDateParsing.TryParseDate(raw.NextPayment);
        var status = WallosStatusMapping.Resolve(raw.State, raw.Active, raw.Inactive);
        var description = ResolveDescription(raw.Notes, raw.Url);
        var (kind, accentColor, icon, catalogId) = WallosKindMapping.Resolve(name, raw.Category, catalog);

        return new WallosImportCandidate(name, kind, accentColor, icon, catalogId, intervalCount, intervalUnit, amount, anchorDate, status, description, warnings);
    }

    /// <summary>"Descripcion: notas y URL unidas."</summary>
    private static string ResolveDescription(string? notes, string? url) =>
        string.Join('\n', new[] { notes, url }.Where(value => !string.IsNullOrWhiteSpace(value)));
}

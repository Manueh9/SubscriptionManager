// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.RegularExpressions;
using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Wallos;

/// <summary>Spec 11.2's "Importe" rule (Fase 6, mini-fase C).</summary>
public static class WallosAmountMapping
{
    // A bare 3-uppercase-letter token — ISO 4217-shaped, catches currency codes spelled out
    // in the price text itself ("USD 9.99") when there's no recognized symbol to go on.
    private static readonly Regex CurrencyCodePattern = new(@"\b[A-Z]{3}\b", RegexOptions.Compiled);

    /// <summary>
    /// "Se extrae el numero de Price/price... si la moneda... no es EUR, se importa el numero
    /// tal cual y se añade el aviso." The amount itself is never converted — only the warning
    /// depends on the detected currency. <paramref name="currencyField"/> is format B's
    /// explicit <c>currency</c> column; format A has no equivalent, so <see cref="DetectCurrency"/>
    /// falls back to scanning <paramref name="priceText"/> itself for that case.
    /// </summary>
    public static (decimal Amount, string? Warning) Resolve(string? priceText, string? currencyField)
    {
        var amount = priceText is null ? 0m : AmountParsing.TryParseAmountText(priceText, '.') ?? 0m;
        var currency = DetectCurrency(priceText, currencyField);

        var warning = currency is not null && !string.Equals(currency, "EUR", StringComparison.OrdinalIgnoreCase)
            ? $"Importe en otra moneda ({currency}): revísalo"
            : null;

        return (amount, warning);
    }

    private static string? DetectCurrency(string? priceText, string? currencyField)
    {
        if (currencyField is not null)
        {
            return currencyField.ToUpperInvariant();
        }

        if (priceText is null)
        {
            return null;
        }

        if (priceText.Contains('€'))
        {
            return "EUR";
        }

        if (priceText.Contains('$'))
        {
            return "USD";
        }

        if (priceText.Contains('£'))
        {
            return "GBP";
        }

        if (priceText.Contains('¥'))
        {
            return "JPY";
        }

        var codeMatch = CurrencyCodePattern.Match(priceText);

        return codeMatch.Success ? codeMatch.Value : null;
    }
}

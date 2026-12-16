// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// Spec 5.6 — the detail screen's price-change badge, total paid to date, and chart series.
/// Unlike every other calculator in this folder, PriceChange.Percent is rounded right here
/// (spec 5.6 defines the field itself as "rounded to 2 decimals" — it's not an amount being
/// prepared for API output, rounding is literally part of the formula).
/// </summary>
public static class ExpensePriceInfoCalculator
{
    public static ExpensePriceInfo Calculate(
        RecurringExpense expense, DateOnly today, IReadOnlyList<ChargeRecord> charges, IReadOnlyList<PriceHistory> priceHistory)
    {
        var priceChange = expense.AmountMode == AmountMode.Fixed
            ? CalculatePriceChange(today, charges, priceHistory)
            : null;

        var totalPaid = charges.Sum(charge => charge.Amount);
        var series = BuildSeries(charges, priceHistory);

        return new ExpensePriceInfo(priceChange, totalPaid, series);
    }

    private static PriceChange? CalculatePriceChange(DateOnly today, IReadOnlyList<ChargeRecord> charges, IReadOnlyList<PriceHistory> priceHistory)
    {
        if (charges.Count > 0)
        {
            var lastCharge = charges.OrderByDescending(charge => charge.Date).ThenByDescending(charge => charge.Id).First();

            // "El cobro más reciente con fecha al menos 11 meses anterior" al último cobro
            // (no a hoy) — para comparar contra el mismo cobro un año atrás incluso si el
            // último cobro ya tiene semanas, con un mes de margen por si la fecha no cae
            // clavada.
            var priorCutoff = lastCharge.Date.AddMonths(-11);
            var priorCharge = charges
                .Where(charge => charge.Date <= priorCutoff)
                .OrderByDescending(charge => charge.Date)
                .ThenByDescending(charge => charge.Id)
                .FirstOrDefault();

            if (priorCharge is not null)
            {
                // "Si existen los dos y el importe es distinto" — si es igual, no hay subida
                // que mostrar; no se cae al historial, los cobros reales ya dieron la respuesta.
                return priorCharge.Amount == lastCharge.Amount || priorCharge.Amount == 0m
                    ? null
                    : new PriceChange(
                        priorCharge.Amount,
                        lastCharge.Amount,
                        Round2((lastCharge.Amount - priorCharge.Amount) / priorCharge.Amount * 100m),
                        priorCharge.Date,
                        lastCharge.Date);
            }
        }

        var cutoff = today.AddMonths(-12);
        var recentChange = priceHistory
            .Where(change => DateOnly.FromDateTime(change.ChangedAt) >= cutoff)
            .OrderByDescending(change => change.ChangedAt)
            .FirstOrDefault();

        if (recentChange is null || recentChange.OldPrice == 0m)
        {
            return null;
        }

        var changedAt = DateOnly.FromDateTime(recentChange.ChangedAt);

        return new PriceChange(
            recentChange.OldPrice,
            recentChange.NewPrice,
            Round2((recentChange.NewPrice - recentChange.OldPrice) / recentChange.OldPrice * 100m),
            changedAt,
            changedAt);
    }

    private static IReadOnlyList<PricePoint> BuildSeries(IReadOnlyList<ChargeRecord> charges, IReadOnlyList<PriceHistory> priceHistory)
    {
        if (charges.Count > 0)
        {
            return charges
                .OrderBy(charge => charge.Date)
                .ThenBy(charge => charge.Id)
                .Select(charge => new PricePoint(charge.Date, charge.Amount))
                .ToList();
        }

        return priceHistory
            .OrderBy(change => change.ChangedAt)
            .Select(change => new PricePoint(DateOnly.FromDateTime(change.ChangedAt), change.NewPrice))
            .ToList();
    }

    private static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}

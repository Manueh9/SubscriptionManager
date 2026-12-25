// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Globalization;
using System.Text.RegularExpressions;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Wallos;

/// <summary>Spec 11.2's "Ciclo" rule (Fase 6, mini-fase C) — from format A's single <c>Payment Cycle</c> text, or format B's <c>cycle</c>/<c>frequency</c> pair.</summary>
public static class WallosCycleMapping
{
    public const string UnrecognizedCycleWarning = "Ciclo no reconocido: revísalo";

    private static readonly Regex EveryNPattern = new(@"^every\s+(\d+)\s+(day|days|week|weeks|month|months|year|years)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static (int IntervalCount, IntervalUnit IntervalUnit, string? Warning) Resolve(string? paymentCycle, string? cycle, string? frequency)
    {
        if (paymentCycle is not null)
        {
            return ResolveFromPaymentCycle(paymentCycle);
        }

        if (cycle is not null)
        {
            return ResolveFromCycleAndFrequency(cycle, frequency);
        }

        return (1, IntervalUnit.Month, UnrecognizedCycleWarning);
    }

    private static (int, IntervalUnit, string?) ResolveFromPaymentCycle(string text)
    {
        switch (text.Trim().ToLowerInvariant())
        {
            case "daily": return (1, IntervalUnit.Day, null);
            case "weekly": return (1, IntervalUnit.Week, null);
            case "monthly": return (1, IntervalUnit.Month, null);
            case "yearly":
            case "annually": return (1, IntervalUnit.Year, null);
            case "biweekly": return (2, IntervalUnit.Week, null);
            case "bimonthly": return (2, IntervalUnit.Month, null);
            case "quarterly": return (3, IntervalUnit.Month, null);
            case "semi-annual":
            case "semiannual": return (6, IntervalUnit.Month, null);
        }

        var match = EveryNPattern.Match(text.Trim());

        if (match.Success)
        {
            var count = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            var unit = TryParseUnitWord(match.Groups[2].Value);

            return unit is null ? (1, IntervalUnit.Month, UnrecognizedCycleWarning) : (count, unit.Value, null);
        }

        return (1, IntervalUnit.Month, UnrecognizedCycleWarning);
    }

    private static (int, IntervalUnit, string?) ResolveFromCycleAndFrequency(string cycleText, string? frequencyText)
    {
        var unit = TryParseUnitWord(cycleText);

        if (unit is null)
        {
            return (1, IntervalUnit.Month, UnrecognizedCycleWarning);
        }

        var count = int.TryParse(frequencyText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 1;

        return (count, unit.Value, null);
    }

    // "day(s)"/"week(s)"/"month(s)"/"year(s)" — singular or plural, both formats use either
    // depending on the count, so the trailing 's' is simply dropped before comparing.
    private static IntervalUnit? TryParseUnitWord(string word) => word.Trim().ToLowerInvariant().TrimEnd('s') switch
    {
        "day" => IntervalUnit.Day,
        "week" => IntervalUnit.Week,
        "month" => IntervalUnit.Month,
        "year" => IntervalUnit.Year,
        _ => null
    };
}

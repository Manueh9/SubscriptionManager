// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// Spec 5.8 (forecast + payday) and 5.9 (savings bucket). Unrounded, like the rest of
/// Calculation/ — the controller rounds at the API boundary.
/// </summary>
public static class ForecastCalculator
{
    private const decimal HuchaMaxChargesPerYear = 6m;

    /// <param name="expenses">Every expense.</param>
    /// <param name="today">"Today".</param>
    /// <param name="days">The forecast window's length, 1-365 (spec 7.2) — the window is [today, today+days], inclusive.</param>
    /// <param name="chargesByExpense">Each expense's own ChargeRecords, keyed by RecurringExpenseId.</param>
    /// <param name="settings">For PaydayDay/PaymentsPerYear/ExtraPayMonths — null payroll fields when PaydayDay is null.</param>
    public static Forecast Calculate(
        IReadOnlyList<RecurringExpense> expenses, DateOnly today, int days, ILookup<int, ChargeRecord> chargesByExpense, AppSettings settings)
    {
        var horizon = today.AddDays(days);
        var charges = GenerateCharges(expenses, chargesByExpense, today, horizon);
        var months = BuildMonths(today, horizon, charges);

        IReadOnlyList<Payday>? paydays = null;
        BeforeNextPayday? beforeNextPayday = null;
        BetweenPaydays? betweenPaydays = null;

        if (settings.PaydayDay is { } paydayDay)
        {
            (paydays, beforeNextPayday, betweenPaydays) = BuildPayroll(paydayDay, settings, today, horizon, expenses, chargesByExpense);
        }

        var hucha = BuildHucha(expenses, today, chargesByExpense);

        return new Forecast(charges, months, paydays, beforeNextPayday, betweenPaydays, hucha);
    }

    private static List<ForecastCharge> GenerateCharges(
        IReadOnlyList<RecurringExpense> expenses, ILookup<int, ChargeRecord> chargesByExpense, DateOnly from, DateOnly to)
    {
        var charges = new List<ForecastCharge>();

        foreach (var expense in expenses)
        {
            var expenseCharges = chargesByExpense[expense.Id].ToList();

            foreach (var date in RecurringExpenseOccurrences.FutureOccurrences(expense, from).TakeWhile(date => date <= to))
            {
                var estimate = EstimatedChargeCalculator.Calculate(expense, date, expenseCharges);
                charges.Add(new ForecastCharge(date, expense.Id, expense.Name, expense.Kind, estimate.Amount, estimate.IsEstimate, expense.AccentColor));
            }
        }

        return charges.OrderBy(charge => charge.Date).ThenBy(charge => charge.Name).ToList();
    }

    private static List<ForecastMonth> BuildMonths(DateOnly today, DateOnly horizon, IReadOnlyList<ForecastCharge> charges)
    {
        var months = new List<ForecastMonth>();
        var monthStart = new DateOnly(today.Year, today.Month, 1);

        while (monthStart <= horizon)
        {
            var monthEnd = monthStart.AddMonths(1).AddDays(-1);
            var from = monthStart < today ? today : monthStart;
            var to = monthEnd > horizon ? horizon : monthEnd;
            var isPartial = from != monthStart || to != monthEnd;

            var inMonth = charges.Where(charge => charge.Date >= from && charge.Date <= to).ToList();

            months.Add(new ForecastMonth(monthStart.Year, monthStart.Month, from, to, isPartial, inMonth.Sum(charge => charge.Amount), inMonth.Count, IsMostExpensive: false));

            monthStart = monthStart.AddMonths(1);
        }

        if (months.Count > 0)
        {
            var highestTotal = months.Max(month => month.Total);
            var winnerIndex = months.FindIndex(month => month.Total == highestTotal);
            months[winnerIndex] = months[winnerIndex] with { IsMostExpensive = true };
        }

        return months;
    }

    private static (IReadOnlyList<Payday> Paydays, BeforeNextPayday BeforeNextPayday, BetweenPaydays BetweenPaydays) BuildPayroll(
        int paydayDay,
        AppSettings settings,
        DateOnly today,
        DateOnly horizon,
        IReadOnlyList<RecurringExpense> expenses,
        ILookup<int, ChargeRecord> chargesByExpense)
    {
        DateOnly PaydayInMonth(int year, int month) => new(year, month, Math.Min(paydayDay, DateTime.DaysInMonth(year, month)));

        bool IsExtraPayMonth(DateOnly date) =>
            settings.PaymentsPerYear == 14 && (settings.ExtraPayMonths & (1 << (date.Month - 1))) != 0;

        var paydays = new List<Payday>();
        var monthCursor = new DateOnly(today.Year, today.Month, 1);

        while (monthCursor <= horizon)
        {
            var payday = PaydayInMonth(monthCursor.Year, monthCursor.Month);

            if (payday >= today && payday <= horizon)
            {
                paydays.Add(new Payday(payday, IsExtraPayMonth(payday)));
            }

            monthCursor = monthCursor.AddMonths(1);
        }

        // The next payday is the first one strictly after today — not bounded by the
        // forecast window, since it's a real calendar fact independent of how far ahead the
        // caller asked to look. If today itself is a payday, it doesn't count: the next one
        // is next month's.
        var nextPaydayMonth = new DateOnly(today.Year, today.Month, 1);
        DateOnly nextPayday;

        while (true)
        {
            var candidate = PaydayInMonth(nextPaydayMonth.Year, nextPaydayMonth.Month);

            if (candidate > today)
            {
                nextPayday = candidate;
                break;
            }

            nextPaydayMonth = nextPaydayMonth.AddMonths(1);
        }

        var paydayAfterNext = PaydayInMonth(nextPayday.AddMonths(1).Year, nextPayday.AddMonths(1).Month);

        var beforeCharges = GenerateCharges(expenses, chargesByExpense, today, nextPayday.AddDays(-1));
        var beforeNextPayday = new BeforeNextPayday(nextPayday, beforeCharges.Sum(charge => charge.Amount), beforeCharges.Count);

        var betweenCharges = GenerateCharges(expenses, chargesByExpense, nextPayday, paydayAfterNext.AddDays(-1));
        var betweenPaydays = new BetweenPaydays(
            nextPayday, paydayAfterNext, betweenCharges.Sum(charge => charge.Amount), betweenCharges.Count, IsExtraPayMonth(nextPayday));

        return (paydays, beforeNextPayday, betweenPaydays);
    }

    private static Hucha BuildHucha(IReadOnlyList<RecurringExpense> expenses, DateOnly today, ILookup<int, ChargeRecord> chargesByExpense)
    {
        var items = new List<HuchaItem>();

        foreach (var expense in expenses)
        {
            if (expense.Status != ExpenseStatus.Active || expense.IsIncomplete)
            {
                continue;
            }

            if (expense.TrialEndDate is { } trialEnd && trialEnd > today)
            {
                continue;
            }

            var charges = chargesByExpense[expense.Id].ToList();
            var cost = ExpenseCostCalculator.Calculate(expense, today, charges);

            if (cost.ChargesPerYear is <= 0 or > HuchaMaxChargesPerYear)
            {
                continue;
            }

            // "El primero > hoy" (spec 5.9) — strictly after, so a charge landing exactly on
            // today doesn't count as the "next" one (it would already have been paid today).
            var nextCharge = RecurringExpenseOccurrences.FutureOccurrences(expense, today.AddDays(1)).FirstOrDefault();

            if (nextCharge == default)
            {
                // No upcoming charge to report against (e.g. EndDate already passed) — nothing
                // meaningful to show for this expense in the bucket.
                continue;
            }

            var previousCharge = RecurringExpenseOccurrences.PreviousOccurrence(expense, today);
            var nextAmount = EstimatedChargeCalculator.Calculate(expense, nextCharge, charges).Amount;

            // Not in the spec's own text: if there's no previous charge yet (e.g. StartDate
            // is still in the future), there's nothing accumulated so far to report either.
            var shouldHaveSaved = previousCharge is { } previous
                ? nextAmount * (today.DayNumber - previous.DayNumber) / (decimal)(nextCharge.DayNumber - previous.DayNumber)
                : 0m;

            items.Add(new HuchaItem(expense.Id, expense.Name, nextCharge, nextAmount, cost.MonthlyEquivalent, shouldHaveSaved));
        }

        return new Hucha(items.Sum(item => item.MonthlyShare), items);
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// Spec 5.5 — events between today and today+90 days (inclusive), for one expense: its
/// cancellation deadline (5.4), and the end of a promo/trial/commitment period if it has
/// one. The spec is silent on whether a Paused/Cancelled/incomplete expense can still
/// raise a PromoEnd/CommitmentEnd event (they're plain date fields, not tied to future
/// charges) — CancellationDeadline and TrialEnd naturally come out empty for such an
/// expense already, since both rely on RecurringExpenseOccurrences. PromoEnd/CommitmentEnd
/// are implemented literally here (the date fires regardless of status); revisit if that
/// turns out to be the wrong call once the API/frontend actually show this.
/// Combining and re-sorting (by date, then by expense name) across every expense is the
/// summary's job (spec 5.7, mini-phase G) — this only returns one expense's own events,
/// already in date order. <paramref name="horizon"/> defaults to today+90 days (spec 5.5);
/// the ICS calendar (spec 11.3, Fase 5) passes its own 12-month window instead — the four
/// event kinds themselves never change, only how far ahead to look for them.
/// </summary>
public static class UpcomingEventCalculator
{
    private const int DefaultHorizonDays = 90;

    public static IReadOnlyList<UpcomingEvent> Calculate(RecurringExpense expense, DateOnly today, IReadOnlyList<ChargeRecord> charges, DateOnly? horizon = null)
    {
        var effectiveHorizon = horizon ?? today.AddDays(DefaultHorizonDays);
        var events = new List<UpcomingEvent>();

        var deadline = CancellationDeadlineCalculator.Calculate(expense, today);

        if (deadline is not null && deadline.Date <= effectiveHorizon)
        {
            events.Add(new UpcomingEvent(
                expense.Id,
                expense.Name,
                expense.Kind,
                expense.AccentColor,
                UpcomingEventType.CancellationDeadline,
                deadline.Date,
                deadline.DaysLeft,
                RenewalDate: deadline.RenewalDate,
                NoticeAmount: expense.NoticeAmount,
                NoticeUnit: expense.NoticeUnit));
        }

        if (expense.PromoEndDate is { } promoEnd && promoEnd >= today && promoEnd <= effectiveHorizon)
        {
            // The amount charged right up until the promo ends — a day before, so the
            // PromoEndDate override inside EstimatedChargeCalculator doesn't kick in yet.
            var currentCharge = EstimatedChargeCalculator.Calculate(expense, promoEnd.AddDays(-1), charges);

            events.Add(new UpcomingEvent(
                expense.Id,
                expense.Name,
                expense.Kind,
                expense.AccentColor,
                UpcomingEventType.PromoEnd,
                promoEnd,
                promoEnd.DayNumber - today.DayNumber,
                CurrentChargeAmount: currentCharge.Amount,
                PriceAfterPromo: expense.PriceAfterPromo));
        }

        if (expense.TrialEndDate is { } trialEnd && trialEnd >= today && trialEnd <= effectiveHorizon)
        {
            // The first real charge is the first occurrence on/after TrialEndDate itself
            // (spec 5.1: a charge landing exactly on TrialEndDate is still charged).
            var firstChargeDate = RecurringExpenseOccurrences.FutureOccurrences(expense, trialEnd).FirstOrDefault();
            var firstChargeAmount = firstChargeDate == default
                ? (decimal?)null
                : EstimatedChargeCalculator.Calculate(expense, firstChargeDate, charges).Amount;

            events.Add(new UpcomingEvent(
                expense.Id,
                expense.Name,
                expense.Kind,
                expense.AccentColor,
                UpcomingEventType.TrialEnd,
                trialEnd,
                trialEnd.DayNumber - today.DayNumber,
                FirstChargeAfterTrialAmount: firstChargeAmount));
        }

        if (expense.CommitmentEndDate is { } commitmentEnd && commitmentEnd >= today && commitmentEnd <= effectiveHorizon)
        {
            events.Add(new UpcomingEvent(
                expense.Id,
                expense.Name,
                expense.Kind,
                expense.AccentColor,
                UpcomingEventType.CommitmentEnd,
                commitmentEnd,
                commitmentEnd.DayNumber - today.DayNumber,
                EarlyCancellationFee: expense.EarlyCancellationFee));
        }

        return events.OrderBy(e => e.Date).ToList();
    }
}

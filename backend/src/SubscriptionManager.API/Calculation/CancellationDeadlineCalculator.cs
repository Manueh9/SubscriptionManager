// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Calculation;

/// <summary>
/// Spec 5.4 — the last day you can cancel and still avoid the next real renewal. Only
/// exists when the expense has a notice period (NoticeAmount + NoticeUnit). Walks the
/// future charges in order; for each one, the deadline is that charge minus the notice
/// period, and the answer is the first deadline that hasn't already passed — not
/// necessarily the very next charge's, if its own deadline is already behind us (spec's
/// own example: notice passed for the upcoming renewal -> the deadline moves out to the
/// one after). Commitment periods don't produce a deadline here — their end is an event
/// instead (spec 5.5).
/// </summary>
public static class CancellationDeadlineCalculator
{
    public static CancellationDeadline? Calculate(RecurringExpense expense, DateOnly today)
    {
        if (expense.NoticeAmount is not { } noticeAmount || expense.NoticeUnit is not { } noticeUnit)
        {
            return null;
        }

        foreach (var renewalDate in RecurringExpenseOccurrences.FutureOccurrences(expense, today))
        {
            var deadline = Subtract(renewalDate, noticeAmount, noticeUnit);

            if (deadline >= today)
            {
                return new CancellationDeadline(deadline, deadline.DayNumber - today.DayNumber, renewalDate);
            }
        }

        return null;
    }

    private static DateOnly Subtract(DateOnly date, int amount, NoticeUnit unit) => unit switch
    {
        NoticeUnit.Day => date.AddDays(-amount),
        NoticeUnit.Week => date.AddDays(-amount * 7),
        NoticeUnit.Month => date.AddMonths(-amount),
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unidad de preaviso no soportada.")
    };
}

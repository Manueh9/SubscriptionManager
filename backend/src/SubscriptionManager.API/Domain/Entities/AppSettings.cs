// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Numerics;

namespace SubscriptionManager.API.Domain.Entities;

/// <summary>
/// A single row (spec 4.7) — there's only ever one <see cref="AppSettings"/>, seeded by the
/// Phase 1 migration. No payroll amount is stored: not needed, and sensitive.
/// </summary>
public class AppSettings
{
    private const int DefaultExtraPayMonths = (1 << 5) | (1 << 11); // June + December

    public int Id { get; private set; }

    public int? PaydayDay { get; private set; }
    public int PaymentsPerYear { get; private set; }
    public int ExtraPayMonths { get; private set; }
    public int ReminderDaysBefore { get; private set; }
    public int ReminderHour { get; private set; }
    public bool IsDemo { get; private set; }

    public AppSettings(
        int? paydayDay = null,
        int paymentsPerYear = 12,
        int extraPayMonths = DefaultExtraPayMonths,
        int reminderDaysBefore = 7,
        int reminderHour = 9,
        bool isDemo = false)
    {
        EnsureIsValid(paydayDay, paymentsPerYear, extraPayMonths, reminderDaysBefore, reminderHour);

        PaydayDay = paydayDay;
        PaymentsPerYear = paymentsPerYear;
        ExtraPayMonths = extraPayMonths;
        ReminderDaysBefore = reminderDaysBefore;
        ReminderHour = reminderHour;
        IsDemo = isDemo;
    }

    // IsDemo isn't editable here on purpose — enabling/disabling demo mode is Phase 7's concern.
    public void UpdateSettings(int? paydayDay, int paymentsPerYear, int extraPayMonths, int reminderDaysBefore, int reminderHour)
    {
        EnsureIsValid(paydayDay, paymentsPerYear, extraPayMonths, reminderDaysBefore, reminderHour);

        PaydayDay = paydayDay;
        PaymentsPerYear = paymentsPerYear;
        ExtraPayMonths = extraPayMonths;
        ReminderDaysBefore = reminderDaysBefore;
        ReminderHour = reminderHour;
    }

    /// <summary>Spec 11.4: "Pone AppSettings.IsDemo = true, nomina el dia 28 y 14 pagas." Leaves the reminder settings untouched — the spec only calls out payroll and the flag itself.</summary>
    public void EnableDemo()
    {
        const int paydayDay = 28;
        const int paymentsPerYear = 14;

        EnsureIsValid(paydayDay, paymentsPerYear, DefaultExtraPayMonths, ReminderDaysBefore, ReminderHour);

        PaydayDay = paydayDay;
        PaymentsPerYear = paymentsPerYear;
        ExtraPayMonths = DefaultExtraPayMonths;
        IsDemo = true;
    }

    /// <summary>Spec 11.4: "DELETE /api/demo... devuelve los ajustes a sus valores por defecto" — every field, not just the ones <see cref="EnableDemo"/> touched, back to exactly what the constructor's own defaults are.</summary>
    public void DisableDemo()
    {
        PaydayDay = null;
        PaymentsPerYear = 12;
        ExtraPayMonths = DefaultExtraPayMonths;
        ReminderDaysBefore = 7;
        ReminderHour = 9;
        IsDemo = false;
    }

    private static void EnsureIsValid(int? paydayDay, int paymentsPerYear, int extraPayMonths, int reminderDaysBefore, int reminderHour)
    {
        if (paydayDay is < 1 or > 31)
        {
            throw new ArgumentOutOfRangeException("El día de nómina debe estar entre 1 y 31.", innerException: null);
        }

        if (paymentsPerYear != 12 && paymentsPerYear != 14)
        {
            throw new ArgumentOutOfRangeException("El número de pagas debe ser 12 o 14.", innerException: null);
        }

        if (paymentsPerYear == 14 && BitOperations.PopCount((uint)extraPayMonths) != 2)
        {
            throw new ArgumentOutOfRangeException("Con 14 pagas, las pagas extra deben marcar exactamente 2 meses.", innerException: null);
        }

        if (reminderDaysBefore is < 1 or > 30)
        {
            throw new ArgumentOutOfRangeException("Los días de antelación del aviso deben estar entre 1 y 30.", innerException: null);
        }

        if (reminderHour is < 0 or > 23)
        {
            throw new ArgumentOutOfRangeException("La hora del aviso debe estar entre 0 y 23.", innerException: null);
        }
    }

    private AppSettings()
    {
        // Required by EF Core.
    }
}

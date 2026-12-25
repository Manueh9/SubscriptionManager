// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Demo;

/// <summary>One historical charge to attach once the expense it belongs to has a real id.</summary>
public sealed record DemoCharge(DateOnly Date, decimal Amount);

/// <summary>One <c>PriceHistory</c> entry to attach once the expense has a real id — spec 5.6's "de X a Y" shown in the acceptance example (spec 7.1).</summary>
public sealed record DemoPriceChange(decimal OldPrice, decimal NewPrice, DateTime ChangedAt);

/// <summary>One of the 14 demo expenses (spec 6), already built, plus whatever needs the real, saved expense id before it can be constructed.</summary>
public sealed record DemoExpenseSeed(RecurringExpense Expense, IReadOnlyList<DemoCharge> Charges, DemoPriceChange? PriceChange);

/// <summary>
/// Spec 6's 14-expense test dataset ("Juego de datos de prueba (y de la demo)"), doubling as
/// spec 11.4's demo data (Fase 7, mini-fase A). Pure: no database access, no I/O — everything
/// it needs (the catalog, already loaded) comes in as a parameter, same split as every other
/// pure engine in this project.
/// </summary>
public static class DemoDataset
{
    /// <summary>Spec 6: "Hoy = viernes 20 de noviembre de 2026" — the day every date in this dataset is written relative to.</summary>
    public static readonly DateOnly ReferenceDate = new(2026, 11, 20);

    /// <summary>
    /// Spec 11.4: "desplazando todas las fechas... por la diferencia entre hoy y el 20 de
    /// noviembre de 2026" — every date below (anchor, promo end, historical charges, the price
    /// change) is written as its literal spec-6 value and shifted by the same number of days
    /// before being used, so the demo always looks current while keeping the exact same
    /// figures spec 6's acceptance table was computed against.
    /// </summary>
    public static IReadOnlyList<DemoExpenseSeed> Build(DateOnly today, CatalogDocument catalog)
    {
        var shiftDays = today.DayNumber - ReferenceDate.DayNumber;

        DateOnly Shift(DateOnly date) => date.AddDays(shiftDays);
        DateTime ShiftDateTime(DateTime date) => date.AddDays(shiftDays);

        CatalogItem CatalogItem(string id) => catalog.Items.First(item => item.Id == id);

        RecurringExpense NewExpense(
            string catalogId, string name, ExpenseKind kind, int intervalCount, IntervalUnit intervalUnit, DateOnly anchorDate, decimal amount,
            AmountMode amountMode = AmountMode.Fixed, int? activeMonths = null,
            int? noticeAmount = null, NoticeUnit? noticeUnit = null, DateOnly? promoEndDate = null, decimal? priceAfterPromo = null)
        {
            var item = CatalogItem(catalogId);

            return new RecurringExpense(
                name: name,
                kind: kind,
                intervalCount: intervalCount,
                intervalUnit: intervalUnit,
                anchorDate: Shift(anchorDate),
                activeMonths: activeMonths,
                amountMode: amountMode,
                amount: amount,
                promoEndDate: promoEndDate is { } p ? Shift(p) : null,
                priceAfterPromo: priceAfterPromo,
                noticeAmount: noticeAmount,
                noticeUnit: noticeUnit,
                accentColor: item.AccentColor,
                icon: item.Icon,
                catalogId: catalogId,
                isDemo: true);
        }

        var seguroHogar = NewExpense(
            "seguro-hogar", "Seguro de hogar", ExpenseKind.Insurance, 1, IntervalUnit.Year,
            new DateOnly(2027, 1, 15), 286.00m, noticeAmount: 1, noticeUnit: NoticeUnit.Month);

        return
        [
            new(NewExpense("spotify", "Spotify", ExpenseKind.Subscription, 1, IntervalUnit.Month, new DateOnly(2026, 11, 21), 11.99m), [], null),
            new(NewExpense("gas", "Gas natural", ExpenseKind.Utility, 1, IntervalUnit.Month, new DateOnly(2026, 11, 24), 36.00m, AmountMode.Variable), [], null),
            new(NewExpense("luz", "Luz", ExpenseKind.Utility, 1, IntervalUnit.Month, new DateOnly(2026, 11, 26), 58.00m, AmountMode.Variable), [], null),
            new(NewExpense("icloud", "iCloud+", ExpenseKind.Subscription, 1, IntervalUnit.Month, new DateOnly(2026, 11, 27), 2.99m), [], null),
            new(NewExpense(
                "fibra-movil", "Fibra y móvil", ExpenseKind.Utility, 1, IntervalUnit.Month, new DateOnly(2026, 12, 1), 45.00m,
                promoEndDate: new DateOnly(2027, 1, 1), priceAfterPromo: 55.00m), [], null),
            new(NewExpense("gimnasio", "Gimnasio", ExpenseKind.Fee, 1, IntervalUnit.Month, new DateOnly(2026, 12, 1), 39.90m), [], null),
            new(NewExpense(
                "extraescolares", "Extraescolares", ExpenseKind.Fee, 1, IntervalUnit.Month, new DateOnly(2026, 12, 1), 60.00m,
                activeMonths: 0b1111_0011_1111), [], null), // septiembre a junio — todos menos julio y agosto
            new(NewExpense("agua", "Agua", ExpenseKind.Utility, 2, IntervalUnit.Month, new DateOnly(2026, 12, 10), 42.00m, AmountMode.Variable), [], null),
            new(NewExpense("netflix", "Netflix", ExpenseKind.Subscription, 1, IntervalUnit.Month, new DateOnly(2026, 12, 18), 14.99m), [], null),
            new(NewExpense("comunidad", "Comunidad", ExpenseKind.Fee, 3, IntervalUnit.Month, new DateOnly(2027, 1, 1), 90.00m), [], null),
            new(
                seguroHogar,
                [
                    new DemoCharge(Shift(new DateOnly(2023, 1, 15)), 241.80m),
                    new DemoCharge(Shift(new DateOnly(2024, 1, 15)), 249.00m),
                    new DemoCharge(Shift(new DateOnly(2025, 1, 15)), 262.40m),
                    new DemoCharge(Shift(new DateOnly(2026, 1, 15)), 286.00m)
                ],
                new DemoPriceChange(262.40m, 286.00m, ShiftDateTime(new DateTime(2026, 1, 15)))),
            new(NewExpense(
                "seguro-coche", "Seguro del coche", ExpenseKind.Insurance, 1, IntervalUnit.Year, new DateOnly(2027, 3, 3), 412.00m,
                noticeAmount: 1, noticeUnit: NoticeUnit.Month), [], null),
            new(NewExpense("amazon-prime", "Amazon Prime", ExpenseKind.Subscription, 1, IntervalUnit.Year, new DateOnly(2027, 3, 12), 49.90m), [], null),
            new(NewExpense(
                "ibi", "IBI", ExpenseKind.Tax, 1, IntervalUnit.Month, new DateOnly(2027, 6, 5), 198.00m,
                activeMonths: 0b0000_0100_0010_0000) // junio y noviembre
                , [], null)
        ];
    }
}

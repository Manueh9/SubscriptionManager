// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Domain.Entities;

namespace SubscriptionManager.API.Backup;

/// <summary>
/// Spec 11.1 (Fase 6, mini-fase A) — assembles the whole backup document from whatever is
/// currently in the database. Pure: every value it needs (settings, expenses, their charges
/// and price history, saved import profiles) is handed in already loaded, nothing is queried
/// here — same split as <c>Calculation/</c> and <c>Calendar/</c> before it.
/// </summary>
public static class BackupBuilder
{
    public const string Format = "subscription-manager-backup";
    public const int Version = 1;

    public static BackupDocument Build(
        AppSettings settings,
        IReadOnlyList<RecurringExpense> expenses,
        ILookup<int, ChargeRecord> chargesByExpense,
        ILookup<int, PriceHistory> priceHistoryByExpense,
        IReadOnlyList<ImportProfile> importProfiles,
        DateTime exportedAt)
    {
        // "Excluye los datos IsDemo" — a demo expense's own charges/price history never get
        // looked up at all once the expense itself is filtered out here.
        var backupExpenses = expenses
            .Where(expense => !expense.IsDemo)
            .Select(expense => ToBackupExpense(expense, chargesByExpense[expense.Id], priceHistoryByExpense[expense.Id]))
            .ToList();

        return new BackupDocument(
            Format,
            Version,
            exportedAt,
            ToBackupSettings(settings),
            backupExpenses,
            importProfiles.Select(ToBackupImportProfile).ToList());
    }

    private static BackupSettings ToBackupSettings(AppSettings settings) => new(
        settings.PaydayDay,
        settings.PaymentsPerYear,
        settings.ExtraPayMonths,
        settings.ReminderDaysBefore,
        settings.ReminderHour,
        settings.IsDemo);

    private static BackupExpense ToBackupExpense(RecurringExpense expense, IEnumerable<ChargeRecord> charges, IEnumerable<PriceHistory> priceHistory) => new(
        expense.Id,
        expense.Name,
        expense.Description,
        expense.Kind,
        expense.Status,
        expense.IntervalCount,
        expense.IntervalUnit,
        expense.AnchorDate,
        expense.ActiveMonths,
        expense.StartDate,
        expense.EndDate,
        expense.AmountMode,
        expense.Amount,
        expense.AmountMin,
        expense.AmountMax,
        expense.CommitmentEndDate,
        expense.EarlyCancellationFee,
        expense.PromoEndDate,
        expense.PriceAfterPromo,
        expense.TrialEndDate,
        expense.NoticeAmount,
        expense.NoticeUnit,
        expense.RemindBeforeCharge,
        expense.RemindBeforeDeadline,
        expense.AccentColor,
        expense.Icon,
        expense.CatalogId,
        expense.CreatedAt,
        expense.UpdatedAt,
        // A demo expense's charges are already excluded wholesale by the caller; this extra
        // filter only guards against the (otherwise impossible) case of a demo charge sitting
        // under a real expense.
        charges.Where(charge => !charge.IsDemo).Select(ToBackupCharge).ToList(),
        priceHistory.Select(ToBackupPriceHistory).ToList());

    private static BackupCharge ToBackupCharge(ChargeRecord charge) => new(
        charge.Id, charge.Date, charge.Amount, charge.Source, charge.BankConcept, charge.DedupKey, charge.CreatedAt);

    private static BackupPriceHistory ToBackupPriceHistory(PriceHistory history) => new(history.Id, history.OldPrice, history.NewPrice, history.ChangedAt);

    private static BackupImportProfile ToBackupImportProfile(ImportProfile profile) => new(
        profile.Id,
        profile.HeaderSignature,
        profile.DateColumn,
        profile.ConceptColumn,
        profile.AmountColumn,
        profile.DebitColumn,
        profile.CreditColumn,
        profile.SignColumn,
        profile.DateFormat,
        profile.DecimalSeparator,
        profile.CreatedAt,
        profile.LastUsedAt);
}

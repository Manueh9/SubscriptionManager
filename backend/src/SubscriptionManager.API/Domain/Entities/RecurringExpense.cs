// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Numerics;
using System.Text.RegularExpressions;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.Domain.Entities;

public class RecurringExpense
{
    private static readonly Regex AccentColorPattern = new(@"^#[0-9A-Fa-f]{6}$");

    private static readonly IReadOnlySet<string> ValidIcons = new HashSet<string>
    {
        "play", "music", "cloud", "box", "terminal", "code", "book", "bolt", "flame",
        "drop", "wifi", "phone", "home", "car", "shield", "heart", "paw", "building",
        "landmark", "gym", "school", "bank", "key", "receipt"
    };

    private static readonly IReadOnlyDictionary<ExpenseKind, (string Color, string Icon)> DefaultsByKind =
        new Dictionary<ExpenseKind, (string Color, string Icon)>
        {
            [ExpenseKind.Subscription] = ("#8C9BB4", "play"),
            [ExpenseKind.Utility] = ("#F5B437", "bolt"),
            [ExpenseKind.Insurance] = ("#50BEAA", "shield"),
            [ExpenseKind.Tax] = ("#B4B9C8", "landmark"),
            [ExpenseKind.Fee] = ("#E65A82", "receipt"),
            [ExpenseKind.Loan] = ("#9678DC", "bank"),
            [ExpenseKind.Other] = ("#8F99AA", "receipt")
        };

    public int Id { get; private set; }

    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;

    public ExpenseKind Kind { get; private set; }
    public ExpenseStatus Status { get; private set; }

    public int IntervalCount { get; private set; }
    public IntervalUnit IntervalUnit { get; private set; }

    public DateOnly? AnchorDate { get; private set; }
    public int? ActiveMonths { get; private set; }
    public DateOnly? StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }

    public AmountMode AmountMode { get; private set; }
    public decimal? Amount { get; private set; }
    public decimal? AmountMin { get; private set; }
    public decimal? AmountMax { get; private set; }

    public DateOnly? CommitmentEndDate { get; private set; }
    public decimal? EarlyCancellationFee { get; private set; }
    public DateOnly? PromoEndDate { get; private set; }
    public decimal? PriceAfterPromo { get; private set; }
    public DateOnly? TrialEndDate { get; private set; }

    public int? NoticeAmount { get; private set; }
    public NoticeUnit? NoticeUnit { get; private set; }

    public bool RemindBeforeCharge { get; private set; }
    public bool RemindBeforeDeadline { get; private set; }

    public string AccentColor { get; private set; } = string.Empty;
    public string Icon { get; private set; } = string.Empty;

    public string? CatalogId { get; private set; }
    public bool IsDemo { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public RecurringExpense(
        string name,
        ExpenseKind kind,
        string description = "",
        int intervalCount = 1,
        IntervalUnit intervalUnit = IntervalUnit.Month,
        DateOnly? anchorDate = null,
        int? activeMonths = null,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        AmountMode amountMode = AmountMode.Fixed,
        decimal? amount = null,
        decimal? amountMin = null,
        decimal? amountMax = null,
        DateOnly? commitmentEndDate = null,
        decimal? earlyCancellationFee = null,
        DateOnly? promoEndDate = null,
        decimal? priceAfterPromo = null,
        DateOnly? trialEndDate = null,
        int? noticeAmount = null,
        NoticeUnit? noticeUnit = null,
        bool remindBeforeDeadline = true,
        string? accentColor = null,
        string? icon = null,
        string? catalogId = null,
        bool isDemo = false)
    {
        var resolvedAccentColor = accentColor ?? DefaultsByKind[kind].Color;
        var resolvedIcon = icon ?? DefaultsByKind[kind].Icon;

        EnsureIsValid(
            name,
            description,
            intervalCount,
            intervalUnit,
            activeMonths,
            startDate,
            endDate,
            amount,
            amountMin,
            amountMax,
            earlyCancellationFee,
            priceAfterPromo,
            noticeAmount,
            noticeUnit,
            resolvedAccentColor,
            resolvedIcon,
            catalogId);

        Name = name;
        Description = description;
        Kind = kind;
        IntervalCount = intervalCount;
        IntervalUnit = intervalUnit;
        AnchorDate = anchorDate;
        ActiveMonths = activeMonths;
        StartDate = startDate;
        EndDate = endDate;
        AmountMode = amountMode;
        Amount = amount;
        AmountMin = amountMin;
        AmountMax = amountMax;
        CommitmentEndDate = commitmentEndDate;
        EarlyCancellationFee = earlyCancellationFee;
        PromoEndDate = promoEndDate;
        PriceAfterPromo = priceAfterPromo;
        TrialEndDate = trialEndDate;
        NoticeAmount = noticeAmount;
        NoticeUnit = noticeUnit;
        RemindBeforeCharge = ChargesPerYear(intervalCount, intervalUnit, activeMonths) <= 6;
        RemindBeforeDeadline = remindBeforeDeadline;
        AccentColor = resolvedAccentColor;
        Icon = resolvedIcon;
        CatalogId = catalogId;
        IsDemo = isDemo;
        Status = ExpenseStatus.Active;
        CreatedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    public void ChangeStatus(ExpenseStatus newStatus)
    {
        if (newStatus == Status)
        {
            throw new ArgumentOutOfRangeException("El nuevo estado no puede ser igual al actual.", innerException: null);
        }

        Status = newStatus;
        UpdatedAt = DateTime.UtcNow;
    }

    // Only for a Fixed expense that already has an Amount — spec 4.5: "se crea un registro
    // cada vez que cambia Amount en un gasto Fixed". Completing an incomplete expense's very
    // first Amount (today, Amount is null) is a different operation, not a "change" with an
    // old value to record — left for the controller design in the next mini-phase.
    public PriceHistory ChangeAmount(decimal newAmount)
    {
        if (AmountMode != AmountMode.Fixed)
        {
            throw new ArgumentException("El importe solo se puede cambiar así en un gasto de importe fijo.");
        }

        if (Amount is null)
        {
            throw new ArgumentException("Este gasto todavía no tiene un importe que cambiar — complétalo primero.");
        }

        var priceHistory = new PriceHistory(this, Amount.Value, newAmount);

        Amount = newAmount;
        UpdatedAt = DateTime.UtcNow;

        return priceHistory;
    }

    // Everything except Status and the amount family (AmountMode/Amount/AmountMin/AmountMax):
    // those go through their own dedicated methods, same split as Subscription.UpdateDetails
    // excluding Price.
    public void UpdateDetails(
        string name,
        ExpenseKind kind,
        string description,
        int intervalCount,
        IntervalUnit intervalUnit,
        DateOnly? anchorDate,
        int? activeMonths,
        DateOnly? startDate,
        DateOnly? endDate,
        DateOnly? commitmentEndDate,
        decimal? earlyCancellationFee,
        DateOnly? promoEndDate,
        decimal? priceAfterPromo,
        DateOnly? trialEndDate,
        int? noticeAmount,
        NoticeUnit? noticeUnit,
        bool remindBeforeCharge,
        bool remindBeforeDeadline,
        string accentColor,
        string icon,
        string? catalogId)
    {
        EnsureIsValid(
            name,
            description,
            intervalCount,
            intervalUnit,
            activeMonths,
            startDate,
            endDate,
            Amount,
            AmountMin,
            AmountMax,
            earlyCancellationFee,
            priceAfterPromo,
            noticeAmount,
            noticeUnit,
            accentColor,
            icon,
            catalogId);

        Name = name;
        Kind = kind;
        Description = description;
        IntervalCount = intervalCount;
        IntervalUnit = intervalUnit;
        AnchorDate = anchorDate;
        ActiveMonths = activeMonths;
        StartDate = startDate;
        EndDate = endDate;
        CommitmentEndDate = commitmentEndDate;
        EarlyCancellationFee = earlyCancellationFee;
        PromoEndDate = promoEndDate;
        PriceAfterPromo = priceAfterPromo;
        TrialEndDate = trialEndDate;
        NoticeAmount = noticeAmount;
        NoticeUnit = noticeUnit;
        RemindBeforeCharge = remindBeforeCharge;
        RemindBeforeDeadline = remindBeforeDeadline;
        AccentColor = accentColor;
        Icon = icon;
        CatalogId = catalogId;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// True when this expense is missing data it needs to count in any total, forecast or
    /// calendar entry (spec 4.3) — still a legitimately saved expense, just not a usable one yet.
    /// </summary>
    public bool IsIncomplete => MissingFields.Count > 0;

    public IReadOnlyList<string> MissingFields
    {
        get
        {
            var missing = new List<string>();

            if (AnchorDate is null)
            {
                missing.Add(nameof(AnchorDate));
            }

            switch (AmountMode)
            {
                case AmountMode.Fixed:
                case AmountMode.Variable:
                    if (Amount is null)
                    {
                        missing.Add(nameof(Amount));
                    }

                    break;
                case AmountMode.Approximate:
                    if (AmountMin is null)
                    {
                        missing.Add(nameof(AmountMin));
                    }

                    if (AmountMax is null)
                    {
                        missing.Add(nameof(AmountMax));
                    }

                    break;
            }

            return missing;
        }
    }

    // Just the chargesPerYear half of spec 5.3 (not the full calendar engine, that's Phase 2) —
    // enough to decide the RemindBeforeCharge default from data the constructor already has.
    private static decimal ChargesPerYear(int intervalCount, IntervalUnit intervalUnit, int? activeMonths)
    {
        var chargesPerYear = intervalUnit switch
        {
            IntervalUnit.Day => 365m / intervalCount,
            IntervalUnit.Week => 52m / intervalCount,
            IntervalUnit.Month => 12m / intervalCount,
            IntervalUnit.Year => 1m / intervalCount,
            _ => throw new ArgumentOutOfRangeException("Unidad de intervalo no soportada.", innerException: null)
        };

        if (activeMonths is not null && intervalUnit != IntervalUnit.Year)
        {
            chargesPerYear *= BitOperations.PopCount((uint)activeMonths.Value) / 12m;
        }

        return chargesPerYear;
    }

    private static void EnsureIsValid(
        string name,
        string description,
        int intervalCount,
        IntervalUnit intervalUnit,
        int? activeMonths,
        DateOnly? startDate,
        DateOnly? endDate,
        decimal? amount,
        decimal? amountMin,
        decimal? amountMax,
        decimal? earlyCancellationFee,
        decimal? priceAfterPromo,
        int? noticeAmount,
        NoticeUnit? noticeUnit,
        string accentColor,
        string icon,
        string? catalogId)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre no puede estar vacío.");
        }

        if (name.Length > 100)
        {
            throw new ArgumentOutOfRangeException("El nombre no puede superar los 100 caracteres.", innerException: null);
        }

        if (description.Length > 500)
        {
            throw new ArgumentOutOfRangeException("La descripción no puede superar los 500 caracteres.", innerException: null);
        }

        if (intervalCount is < 1 or > 365)
        {
            throw new ArgumentOutOfRangeException("El intervalo debe estar entre 1 y 365.", innerException: null);
        }

        if (activeMonths is not null)
        {
            if (intervalUnit == IntervalUnit.Year)
            {
                throw new ArgumentOutOfRangeException("Los meses activos no se pueden usar con una unidad de intervalo anual.", innerException: null);
            }

            if (activeMonths is < 1 or > 0b1111_1111_1111)
            {
                throw new ArgumentOutOfRangeException("Los meses activos deben marcar al menos un mes válido.", innerException: null);
            }
        }

        if (startDate is not null && endDate is not null && endDate < startDate)
        {
            throw new ArgumentOutOfRangeException("La fecha de fin no puede ser anterior a la fecha de inicio.", innerException: null);
        }

        if (amount is < 0)
        {
            throw new ArgumentOutOfRangeException("El importe no puede ser negativo.", innerException: null);
        }

        if (amountMin is < 0)
        {
            throw new ArgumentOutOfRangeException("El importe mínimo no puede ser negativo.", innerException: null);
        }

        if (amountMax is < 0)
        {
            throw new ArgumentOutOfRangeException("El importe máximo no puede ser negativo.", innerException: null);
        }

        if (amountMin is not null && amountMax is not null && amountMax < amountMin)
        {
            throw new ArgumentOutOfRangeException("El importe máximo no puede ser menor que el mínimo.", innerException: null);
        }

        if (earlyCancellationFee is < 0)
        {
            throw new ArgumentOutOfRangeException("La penalización por cancelación anticipada no puede ser negativa.", innerException: null);
        }

        if (priceAfterPromo is < 0)
        {
            throw new ArgumentOutOfRangeException("El precio tras la promoción no puede ser negativo.", innerException: null);
        }

        if (noticeAmount is null != noticeUnit is null)
        {
            throw new ArgumentException("El preaviso necesita tanto la cantidad como la unidad, o ninguna de las dos.");
        }

        if (noticeAmount is < 1 or > 365)
        {
            throw new ArgumentOutOfRangeException("El preaviso debe estar entre 1 y 365.", innerException: null);
        }

        if (!AccentColorPattern.IsMatch(accentColor))
        {
            throw new ArgumentException("El color debe tener el formato #RRGGBB.");
        }

        if (!ValidIcons.Contains(icon))
        {
            throw new ArgumentException("El icono no es una clave válida.");
        }

        if (catalogId is { Length: > 50 })
        {
            throw new ArgumentOutOfRangeException("El id de catálogo no puede superar los 50 caracteres.", innerException: null);
        }
    }

    private RecurringExpense()
    {
        // Required by EF Core.
    }
}

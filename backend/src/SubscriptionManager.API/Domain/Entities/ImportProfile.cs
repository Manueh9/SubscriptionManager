// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text.RegularExpressions;

namespace SubscriptionManager.API.Domain.Entities;

public class ImportProfile
{
    private static readonly Regex HeaderSignaturePattern = new(@"^[0-9a-f]{64}$");

    private static readonly IReadOnlySet<string> ValidDateFormats = new HashSet<string>
    {
        "dd/MM/yyyy", "dd-MM-yyyy", "dd.MM.yyyy", "dd/MM/yy", "yyyy-MM-dd", "yyyy/MM/dd"
    };

    public int Id { get; private set; }

    public string HeaderSignature { get; private set; } = string.Empty;

    public int DateColumn { get; private set; }
    public int ConceptColumn { get; private set; }

    public int? AmountColumn { get; private set; }
    public int? DebitColumn { get; private set; }
    public int? CreditColumn { get; private set; }
    public int? SignColumn { get; private set; }

    public string? DateFormat { get; private set; }
    public char? DecimalSeparator { get; private set; }

    public DateTime CreatedAt { get; private set; }
    public DateTime LastUsedAt { get; private set; }

    public ImportProfile(
        string headerSignature,
        int dateColumn,
        int conceptColumn,
        int? amountColumn = null,
        int? debitColumn = null,
        int? creditColumn = null,
        int? signColumn = null,
        string? dateFormat = null,
        char? decimalSeparator = null)
    {
        EnsureIsValid(
            headerSignature, dateColumn, conceptColumn, amountColumn, debitColumn, creditColumn, signColumn, dateFormat, decimalSeparator);

        HeaderSignature = headerSignature;
        DateColumn = dateColumn;
        ConceptColumn = conceptColumn;
        AmountColumn = amountColumn;
        DebitColumn = debitColumn;
        CreditColumn = creditColumn;
        SignColumn = signColumn;
        DateFormat = dateFormat;
        DecimalSeparator = decimalSeparator;
        CreatedAt = DateTime.UtcNow;
        LastUsedAt = CreatedAt;
    }

    /// <summary>
    /// Bumps <see cref="LastUsedAt"/> — called when a new file's header matches this
    /// profile's signature and it gets applied directly (spec 9.4, usedSavedProfile: true).
    /// </summary>
    public void MarkUsed() => LastUsedAt = DateTime.UtcNow;

    private static void EnsureIsValid(
        string headerSignature,
        int dateColumn,
        int conceptColumn,
        int? amountColumn,
        int? debitColumn,
        int? creditColumn,
        int? signColumn,
        string? dateFormat,
        char? decimalSeparator)
    {
        if (!HeaderSignaturePattern.IsMatch(headerSignature))
        {
            throw new ArgumentException("La firma de cabecera debe ser un hash SHA-256 en hexadecimal (64 caracteres).");
        }

        if (dateColumn < 0)
        {
            throw new ArgumentOutOfRangeException("La columna de fecha no puede ser negativa.", innerException: null);
        }

        if (conceptColumn < 0)
        {
            throw new ArgumentOutOfRangeException("La columna de concepto no puede ser negativa.", innerException: null);
        }

        if (amountColumn is < 0 || debitColumn is < 0 || creditColumn is < 0 || signColumn is < 0)
        {
            throw new ArgumentOutOfRangeException("Ninguna columna puede ser negativa.", innerException: null);
        }

        if ((debitColumn is null) != (creditColumn is null))
        {
            throw new ArgumentException("Cargo y abono necesitan las dos columnas, o ninguna.");
        }

        var hasAmountColumn = amountColumn is not null;
        var hasDebitAndCredit = debitColumn is not null && creditColumn is not null;

        if (hasAmountColumn == hasDebitAndCredit)
        {
            throw new ArgumentException(
                "Hace falta la columna de importe, o las de cargo y abono, pero no las dos a la vez ni ninguna.");
        }

        if (dateFormat is not null && !ValidDateFormats.Contains(dateFormat))
        {
            throw new ArgumentException("El formato de fecha no es uno de los reconocidos por el importador.");
        }

        if (decimalSeparator is not null and not ('.' or ','))
        {
            throw new ArgumentException("El separador decimal debe ser '.' o ','.");
        }
    }

    private ImportProfile()
    {
        // Required by EF Core.
    }
}

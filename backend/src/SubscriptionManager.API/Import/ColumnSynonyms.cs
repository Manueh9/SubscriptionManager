// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Import;

/// <summary>The data a column can hold, per spec 9.4. <see cref="Balance"/> and <see cref="Sign"/> are never the final mapping's primary role, only tie-breaking/detection aids.</summary>
public enum ImportField
{
    Date,
    Concept,
    Amount,
    Debit,
    Credit,
    Balance,
    Sign
}

/// <summary>
/// Spec 9.4's literal synonym lists — "en minusculas, sin tildes, recortados", used only to
/// break ties between columns that are already equally valid by content.
/// </summary>
public static class ColumnSynonyms
{
    private static readonly IReadOnlyDictionary<ImportField, IReadOnlySet<string>> Synonyms = new Dictionary<ImportField, IReadOnlySet<string>>
    {
        [ImportField.Date] = Set(
            "fecha", "fecha operacion", "f. operacion", "fecha valor", "f. valor",
            "data", "data operacio", "date", "transaction date", "booking date"),
        [ImportField.Concept] = Set(
            "concepto", "descripcion", "detalle", "movimiento", "observaciones",
            "concepte", "descripcio", "description", "details", "payee"),
        [ImportField.Amount] = Set("importe", "cantidad", "importe (eur)", "import", "amount"),
        [ImportField.Debit] = Set("cargo", "debe", "salidas", "carrec", "debit", "withdrawal"),
        [ImportField.Credit] = Set("abono", "haber", "entradas", "abonament", "credit", "deposit"),
        [ImportField.Balance] = Set("saldo", "saldo disponible", "balance"),
        [ImportField.Sign] = Set("d/h", "signo", "tipo"),
    };

    /// <summary>Spec 9.3's "coincide con sinonimos" header-scoring signal: true if the text matches any field's synonym list.</summary>
    public static bool IsKnownSynonym(string text) => Synonyms.Values.Any(set => set.Contains(TextNormalization.Normalize(text)));

    /// <summary>True if the text is one of <paramref name="field"/>'s synonyms.</summary>
    public static bool Matches(ImportField field, string text) => Synonyms[field].Contains(TextNormalization.Normalize(text));

    /// <summary>
    /// Spec 9.4's date tie-breaker: "se prefiere la que coincide con un sinonimo de
    /// 'operacion'" — a header containing "operacion"/"operacio", as opposed to "valor".
    /// </summary>
    public static bool MatchesOperationDateHint(string text) => TextNormalization.Normalize(text).Contains("operacio");

    private static IReadOnlySet<string> Set(params string[] values) => values.ToHashSet();
}

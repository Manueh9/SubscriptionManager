// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.4's "en minusculas, sin tildes, recortados" synonym/signature rule, shared by
/// <see cref="ColumnSynonyms"/>, <see cref="HeaderSignature"/> and <see cref="HeaderDetection"/>
/// so the three agree on what "the same header text" means. <see cref="StripAccents"/> and
/// <see cref="CollapseWhitespace"/> are exposed separately too, for <see cref="ConceptGrouping"/>
/// (spec 9.6), which needs the same accent-stripping but uppercase, not lowercase.
/// </summary>
public static class TextNormalization
{
    private static readonly Regex InternalWhitespace = new(@"\s+", RegexOptions.Compiled);

    /// <summary>Lowercase, diacritics stripped, trimmed, internal whitespace collapsed to single spaces.</summary>
    public static string Normalize(string text) => CollapseWhitespace(StripAccents(text.Trim().ToLowerInvariant()));

    /// <summary>Decomposes to <c>FormD</c> (each accented letter splits into its base letter plus a separate accent mark), drops every accent mark, and recomposes to <c>FormC</c>. Case is left untouched.</summary>
    public static string StripAccents(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(ch);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Collapses any run of internal whitespace to a single space, and trims the ends.</summary>
    public static string CollapseWhitespace(string text) => InternalWhitespace.Replace(text, " ").Trim();
}

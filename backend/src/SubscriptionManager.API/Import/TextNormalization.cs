// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.4's "en minusculas, sin tildes, recortados" synonym/signature rule, shared by
/// <see cref="ColumnSynonyms"/>, <see cref="HeaderSignature"/> and <see cref="HeaderDetection"/>
/// so the three agree on what "the same header text" means.
/// </summary>
public static class TextNormalization
{
    private static readonly Regex InternalWhitespace = new(@"\s+", RegexOptions.Compiled);

    /// <summary>Lowercase, diacritics stripped, trimmed, internal whitespace collapsed to single spaces.</summary>
    public static string Normalize(string text)
    {
        var decomposed = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(ch);
            }
        }

        var withoutAccents = builder.ToString().Normalize(NormalizationForm.FormC);
        return InternalWhitespace.Replace(withoutAccents, " ").Trim();
    }
}

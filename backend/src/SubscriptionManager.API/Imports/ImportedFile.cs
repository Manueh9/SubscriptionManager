// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.Imports;

/// <summary>
/// One uploaded file, as kept inside an <see cref="ImportSession"/>. <see cref="Content"/> is
/// the raw bytes, held only in memory (spec 9.2's privacy rule) so a later correction to the
/// mapping or sheet (spec 7.4's <c>PUT .../mapping</c>) can re-run <see cref="FileAnalysis"/>
/// without asking the user to upload the file again.
/// </summary>
public sealed class ImportedFile
{
    public required string Id { get; init; }

    public required string FileName { get; init; }

    public required byte[] Content { get; init; }

    public required FileAnalysisResult Analysis { get; set; }
}

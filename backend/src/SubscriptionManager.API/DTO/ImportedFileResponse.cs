// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using SubscriptionManager.API.Import;

namespace SubscriptionManager.API.DTO;

/// <summary>Spec 7.4's per-file shape inside <see cref="ImportSessionResponse"/>.</summary>
public sealed record ImportedFileResponse(
    string FileId,
    string FileName,
    string SheetName,
    IReadOnlyList<string> Sheets,
    int RowCount,
    DateOnly? DateFrom,
    DateOnly? DateTo,
    ImportColumnMappingResponse Mapping,
    IReadOnlyList<string> Columns,
    ImportConfidence MappingConfidence,
    bool NeedsConfirmation,
    bool UsedSavedProfile,
    IReadOnlyList<MovementResponse> SampleRows,
    int SkippedRows);

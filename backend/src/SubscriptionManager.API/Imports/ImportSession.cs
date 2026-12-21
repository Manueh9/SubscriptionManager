// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.Imports;

/// <summary>Spec 9.9: "una sesion puede tener varios ficheros." Lives only in <see cref="ImportSessionStore"/>'s cache — never the database.</summary>
public sealed class ImportSession
{
    public required string Id { get; init; }

    public List<ImportedFile> Files { get; } = [];
}

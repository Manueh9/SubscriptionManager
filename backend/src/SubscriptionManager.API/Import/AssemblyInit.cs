// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Runtime.CompilerServices;
using System.Text;

namespace SubscriptionManager.API.Import;

/// <summary>
/// Spec 9.2: .xls files and the Windows-1252 CSV fallback both need code-page encodings
/// that .NET Core doesn't register by default — only Unicode ones are available otherwise.
/// A module initializer, not a line in Program.cs, so this registers itself the moment this
/// assembly loads regardless of who's using it — the real app (via Main), or a unit test
/// that calls <see cref="SpreadsheetReader"/> directly and never runs Main at all.
/// </summary>
internal static class AssemblyInit
{
    [ModuleInitializer]
    internal static void RegisterCodePages() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

// Whole days between two ISO dates (YYYY-MM-DD), both inclusive endpoints handled by the
// caller. `T00:00:00` avoids the UTC-midnight shift `new Date("2026-11-18")` alone would cause
// west of UTC — same fix as formatShortDate (lib/format.ts).
export function daysBetween(fromIso: string, toIso: string): number {
  const from = new Date(`${fromIso}T00:00:00`);
  const to = new Date(`${toIso}T00:00:00`);
  return Math.round((to.getTime() - from.getTime()) / 86_400_000);
}

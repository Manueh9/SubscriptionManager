// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { IntervalUnit } from "../api/types";

function popCount(mask: number): number {
  let count = 0;
  let remaining = mask;
  while (remaining !== 0) {
    count += remaining & 1;
    remaining >>>= 1;
  }
  return count;
}

// Ported from RecurringExpense.ChargesPerYear (Domain/Entities/RecurringExpense.cs) — the
// backend never exposes this directly (detections aren't real expenses yet, so there's no
// `chargesPerYear`/`monthlyEquivalent` field to read), but the import review screen needs a
// running "total mensual de lo marcado" (spec 12.1 item 2) before anything is actually saved.
export function estimateChargesPerYear(intervalCount: number, intervalUnit: IntervalUnit, activeMonths: number | null): number {
  let chargesPerYear: number;
  switch (intervalUnit) {
    case "Day":
      chargesPerYear = 365 / intervalCount;
      break;
    case "Week":
      chargesPerYear = 52 / intervalCount;
      break;
    case "Month":
      chargesPerYear = 12 / intervalCount;
      break;
    case "Year":
      chargesPerYear = 1 / intervalCount;
      break;
  }

  if (activeMonths != null && intervalUnit !== "Year") {
    chargesPerYear *= popCount(activeMonths) / 12;
  }

  return chargesPerYear;
}

export function estimateMonthlyEquivalent(
  amount: number,
  intervalCount: number,
  intervalUnit: IntervalUnit,
  activeMonths: number | null,
): number {
  return (amount * estimateChargesPerYear(intervalCount, intervalUnit, activeMonths)) / 12;
}

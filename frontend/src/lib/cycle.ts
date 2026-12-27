// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { IntervalUnit } from "../api/types";
import { formatCurrency, formatShortDate } from "./format";

const MONTH_ABBR = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

// ActiveMonths is a 12-bit mask, bit 0 = January (Domain/Entities/RecurringExpense.cs,
// OccurrenceMath.cs). Returns a "sep–jun" style label only when the active months form a
// single contiguous run (allowing wraparound across December/January) — the one shape spec
// 12.3's example covers. Any other shape (a scattered, non-contiguous set) falls back to null,
// left to the caller.
function activeMonthsRangeLabel(mask: number): string | null {
  const isActive = (month: number) => (mask & (1 << (((month % 12) + 12) % 12))) !== 0;
  const activeCount = Array.from({ length: 12 }, (_, m) => m).filter(isActive).length;
  if (activeCount === 0 || activeCount === 12) return null;

  const runStarts = Array.from({ length: 12 }, (_, m) => m).filter((m) => isActive(m) && !isActive(m - 1));
  if (runStarts.length !== 1) return null;

  const start = runStarts[0];
  let end = start;
  while (isActive(end + 1)) end = (end + 1) % 12;

  return `${MONTH_ABBR[start]}–${MONTH_ABBR[end]}`;
}

interface CycleInfo {
  intervalUnit: IntervalUnit;
  intervalCount: number;
  activeMonths: number | null;
}

// Dashboard.es.md § 4.7 / spec 12.3: the cycle label on a card's top-right ("mensual", "cada 2
// meses", "trimestral", "anual", "sep–jun"...).
export function cycleLabel(expense: CycleInfo): string {
  if (expense.activeMonths != null) {
    const rangeLabel = activeMonthsRangeLabel(expense.activeMonths);
    if (rangeLabel) return rangeLabel;
  }

  const { intervalUnit, intervalCount } = expense;
  switch (intervalUnit) {
    case "Day":
      return intervalCount === 1 ? "diario" : `cada ${intervalCount} días`;
    case "Week":
      return intervalCount === 1 ? "semanal" : `cada ${intervalCount} semanas`;
    case "Month":
      if (intervalCount === 1) return "mensual";
      if (intervalCount === 3) return "trimestral";
      if (intervalCount === 6) return "semestral";
      return `cada ${intervalCount} meses`;
    case "Year":
      return intervalCount === 1 ? "anual" : `cada ${intervalCount} años`;
  }
}

// Dashboard.es.md § 4.7's border rule ("mensuales" vs "anuales") predates spec 12.3's wider
// set of interval units — read here as "does this cycle run in whole years".
export function isAnnualCycle(intervalUnit: IntervalUnit): boolean {
  return intervalUnit === "Year";
}

interface ChargesPerYearInfo {
  chargesPerYear: number;
  nextChargeAmount: number;
  nextChargeDate: string | null;
  isEstimate: boolean;
}

// Spec 12.3: the card's back shows chargesPerYear as "10 cargos de 60 €" / "6 cargos de ≈ 42
// €" / "1 cargo · vie 15 ene" — a single yearly charge reads as a date, not a count.
export function chargesPerYearDetail(expense: ChargesPerYearInfo): string {
  if (expense.chargesPerYear <= 1) {
    return expense.nextChargeDate ? `1 cargo · ${formatShortDate(expense.nextChargeDate)}` : "1 cargo";
  }
  return `${expense.chargesPerYear} cargos de ${formatCurrency(expense.nextChargeAmount, { estimate: expense.isEstimate })}`;
}

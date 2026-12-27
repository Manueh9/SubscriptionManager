// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

// Dashboard.es.md § 2 "Formato de datos": `toLocaleString('es-ES')` skips the thousands dot on
// four-digit numbers (a real ICU quirk, confirmed in Node: "1945,20", not "1.945,20") — `de-DE`
// uses the same grouping/decimal characters Spanish readers expect, so we format with that
// locale and append " €" ourselves instead of using `style: "currency"` (which would put the
// currency symbol in the wrong place for `de-DE`, right after the number with no space).
const amountFormatter = new Intl.NumberFormat("de-DE", {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

export function formatAmount(amount: number): string {
  return amountFormatter.format(amount);
}

export function formatCurrency(amount: number, options: { estimate?: boolean } = {}): string {
  const prefix = options.estimate ? "≈ " : "";
  return `${prefix}${formatAmount(amount)} €`;
}

// "mié 18 nov" — Intl's es-ES short format inserts a comma after the weekday ("mié, 18 nov")
// that the design doesn't want, so the parts are joined by hand instead of using `.format()`.
const shortDateFormatter = new Intl.DateTimeFormat("es-ES", {
  weekday: "short",
  day: "numeric",
  month: "short",
});

export function formatShortDate(isoDate: string): string {
  const date = new Date(`${isoDate}T00:00:00`);
  const parts = shortDateFormatter.formatToParts(date);
  const byType = Object.fromEntries(parts.map((part) => [part.type, part.value]));
  return `${byType.weekday} ${byType.day} ${byType.month}`;
}

const dayMonthFormatter = new Intl.DateTimeFormat("es-ES", { day: "numeric", month: "short" });

// "15 dic" — no weekday, unlike formatShortDate. Used for badges and other tight spaces.
export function formatDayMonth(isoDate: string): string {
  return dayMonthFormatter.format(new Date(`${isoDate}T00:00:00`));
}

const percentFormatter = new Intl.NumberFormat("es-ES", {
  minimumFractionDigits: 1,
  maximumFractionDigits: 1,
});

export function formatPercent(value: number): string {
  return `${percentFormatter.format(value)} %`;
}

// Spec 5.6's example: a price change of +8.99% shows as "+9,0 %" — formatPercent already
// handles the minus sign for a drop, this just adds the plus sign for a rise.
export function formatSignedPercent(value: number): string {
  return `${value >= 0 ? "+" : ""}${formatPercent(value)}`;
}

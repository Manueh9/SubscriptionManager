// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

export type Rgb = [number, number, number];

// tokens.css --chart-color-1..4, in the same "most to least spend" order the design and the
// backend (ExpensesSummaryCalculator, OrderByDescending) already agree on.
const BASE_CHART_COLORS: Rgb[] = [
  [238, 242, 248],
  [201, 211, 226],
  [148, 162, 184],
  [95, 110, 134],
];

function lerp(a: number, b: number, t: number): number {
  return a + (b - a) * t;
}

// Temporary: every kind's slice uses the same single color for now (the lightest token —
// what "Subscription" already showed) instead of ranking by spend. Per-kind color comes back
// later.
export function chartPalette(count: number): Rgb[] {
  if (count <= 0) return [];
  return Array.from({ length: count }, () => BASE_CHART_COLORS[0]);
}

// Dashboard.es.md § 4.5: "cada suscripción usa el color de su categoría aclarado
// progresivamente" (the outer ring). `amount` of 0 returns the color unchanged.
export function lighten([r, g, b]: Rgb, amount: number): Rgb {
  const t = Math.min(Math.max(amount, 0), 1);
  return [lerp(r, 255, t), lerp(g, 255, t), lerp(b, 255, t)];
}

export function rgbToCss([r, g, b]: Rgb): string {
  return `rgb(${Math.round(r)}, ${Math.round(g)}, ${Math.round(b)})`;
}

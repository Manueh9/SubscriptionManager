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

function sampleBaseGradient(t: number): Rgb {
  const segments = BASE_CHART_COLORS.length - 1;
  const scaled = Math.min(Math.max(t, 0), 1) * segments;
  const index = Math.min(Math.floor(scaled), segments - 1);
  const localT = scaled - index;
  const [r1, g1, b1] = BASE_CHART_COLORS[index];
  const [r2, g2, b2] = BASE_CHART_COLORS[index + 1];
  return [lerp(r1, r2, localT), lerp(g1, g2, localT), lerp(b1, b2, localT)];
}

// Dashboard.es.md § 4.5's "pendiente de decidir": the 4 chart colors aren't enough once there
// are more than 4 expense kinds with spend. Decided here: up to 4, use the exact 4 tokens (the
// common case, pixel-identical to the design); beyond that, sample `count` evenly-spaced points
// along the same light-to-dark gradient those 4 colors already trace out, so "lighter = more
// spend" stays true regardless of how many kinds exist.
export function chartPalette(count: number): Rgb[] {
  if (count <= 0) return [];
  if (count <= BASE_CHART_COLORS.length) {
    return BASE_CHART_COLORS.slice(0, count);
  }
  return Array.from({ length: count }, (_, i) => sampleBaseGradient(i / (count - 1)));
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

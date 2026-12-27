// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

interface Point {
  x: number;
  y: number;
}

// 0° is 12 o'clock, increasing clockwise — Dashboard.es.md § 4.5: "empiezan a las 12 y giran en
// sentido horario".
function polarToCartesian(cx: number, cy: number, r: number, angleDeg: number): Point {
  const angleRad = (angleDeg * Math.PI) / 180;
  return { x: cx + r * Math.sin(angleRad), y: cy - r * Math.cos(angleRad) };
}

// A donut-ring slice between two angles and two radii, as a single filled SVG path: out along
// the outer radius, in along the inner radius, back the other way. `endAngle` is nudged away
// from a full 360° sweep — a single arc command can't describe a complete circle.
export function arcSlicePath(
  cx: number,
  cy: number,
  innerR: number,
  outerR: number,
  startAngle: number,
  endAngle: number,
): string {
  const span = Math.min(endAngle - startAngle, 359.99);
  const clampedEnd = startAngle + span;
  const largeArc = span > 180 ? 1 : 0;

  const outerStart = polarToCartesian(cx, cy, outerR, startAngle);
  const outerEnd = polarToCartesian(cx, cy, outerR, clampedEnd);
  const innerEnd = polarToCartesian(cx, cy, innerR, clampedEnd);
  const innerStart = polarToCartesian(cx, cy, innerR, startAngle);

  return [
    `M ${outerStart.x} ${outerStart.y}`,
    `A ${outerR} ${outerR} 0 ${largeArc} 1 ${outerEnd.x} ${outerEnd.y}`,
    `L ${innerEnd.x} ${innerEnd.y}`,
    `A ${innerR} ${innerR} 0 ${largeArc} 0 ${innerStart.x} ${innerStart.y}`,
    "Z",
  ].join(" ");
}

export interface SliceAngles {
  start: number;
  end: number;
}

// Splits `amounts` proportionally across [rangeStart, rangeEnd] (360° for the inner ring, or
// one kind's own slice for the outer ring's subdivision), each slice shrunk by `gapDeg` total
// (half on each side) — Dashboard.es.md § 4.5's "pequeña separación entre porciones".
export function computeSlices(
  amounts: number[],
  gapDeg: number,
  rangeStart = 0,
  rangeEnd = 360,
): SliceAngles[] {
  const total = amounts.reduce((sum, amount) => sum + amount, 0);
  const rangeSpan = rangeEnd - rangeStart;
  if (total <= 0) {
    return amounts.map(() => ({ start: rangeStart, end: rangeStart }));
  }

  let angle = rangeStart;
  return amounts.map((amount) => {
    const span = (amount / total) * rangeSpan;
    const start = angle + gapDeg / 2;
    const end = Math.max(start, angle + span - gapDeg / 2);
    angle += span;
    return { start, end };
  });
}

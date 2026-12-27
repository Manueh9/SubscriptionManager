// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { ExpenseKind } from "../api/types";

export type EngravingPattern = "circles" | "arcs" | "rays" | "diamonds";

// Spec 12.3's table: engraving moves from category to kind.
const ENGRAVING_BY_KIND: Record<ExpenseKind, EngravingPattern> = {
  Subscription: "circles",
  Utility: "arcs",
  Insurance: "rays",
  Fee: "rays",
  Tax: "diamonds",
  Loan: "diamonds",
  Other: "arcs",
};

// Dashboard.es.md § 4.7's background engraving, at 10-16% opacity of the card's own accent
// color — built from CSS gradients instead of hand-drawn SVG, since all four patterns
// (concentric circles/arcs from a corner, rays from a corner, a diamond grid) are themselves
// just repeating gradients once you squint at them.
export function engravingBackground(kind: ExpenseKind, accentColor: string, opacity = 0.13): string {
  const pattern = ENGRAVING_BY_KIND[kind];
  const tint = withOpacity(accentColor, opacity);

  switch (pattern) {
    case "circles":
      // Concentric rings from the top-right corner.
      return `repeating-radial-gradient(circle at 100% 0%, ${tint} 0px, ${tint} 1.5px, transparent 1.5px, transparent 16px)`;
    case "arcs":
      // Same technique, anchored at the opposite corner — reads as broad arcs sweeping in.
      return `repeating-radial-gradient(circle at 0% 100%, ${tint} 0px, ${tint} 1.5px, transparent 1.5px, transparent 20px)`;
    case "rays":
      // Rays fanning out from a corner.
      return `repeating-conic-gradient(from 180deg at 100% 100%, ${tint} 0deg 1.2deg, transparent 1.2deg 9deg)`;
    case "diamonds":
      // Spec's "líneas a 45° y −45° cada 9px" — two crossed sets of diagonal stripes.
      return [
        `repeating-linear-gradient(45deg, ${tint} 0px, ${tint} 1px, transparent 1px, transparent 9px)`,
        `repeating-linear-gradient(-45deg, ${tint} 0px, ${tint} 1px, transparent 1px, transparent 9px)`,
      ].join(", ");
  }
}

export function withOpacity(hexColor: string, opacity: number): string {
  const hex = hexColor.replace("#", "");
  const r = Number.parseInt(hex.slice(0, 2), 16);
  const g = Number.parseInt(hex.slice(2, 4), 16);
  const b = Number.parseInt(hex.slice(4, 6), 16);
  return `rgba(${r}, ${g}, ${b}, ${opacity})`;
}

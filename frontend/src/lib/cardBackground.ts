// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { ExpenseKind } from "../api/types";
import { engravingBackground, withOpacity } from "./engraving";

// Dashboard.es.md § 4.7's 5 background layers, top to bottom, as one `background-image` list
// (CSS stacks the first-listed image on top — same order the design describes). A best-effort
// read of the design's prose into gradients; there's no way to check the result in a real
// browser in this environment, so this leans simple and plausible over pixel-exact.
export function cardBackgroundLayers(kind: ExpenseKind, accentColor: string): string {
  const engraving = engravingBackground(kind, accentColor, 0.13);
  const bottomDarken = "linear-gradient(0deg, rgba(0, 0, 0, 0.5), transparent 46%)";
  const waves = [
    { opacity: 0.5, inset: 110 },
    { opacity: 0.32, inset: 114 },
    { opacity: 0.2, inset: 118 },
  ]
    .map(
      ({ opacity, inset }) =>
        `radial-gradient(ellipse 260px 460px at ${inset}% 50%, ${withOpacity(accentColor, opacity)}, transparent 60%)`,
    )
    .join(", ");
  const veil = `linear-gradient(90deg, transparent 30%, ${withOpacity(accentColor, 0.28)} 100%)`;
  const base = "var(--gradient-card-base)";

  return [engraving, bottomDarken, waves, veil, base].join(", ");
}

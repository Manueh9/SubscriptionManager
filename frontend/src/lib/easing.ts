// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import gsap from "gsap";
import { CustomEase } from "gsap/CustomEase";

gsap.registerPlugin(CustomEase);

// CustomEase.create registers the ease globally under `name` (a GSAP-wide registry) and
// returns that same name — gsap.to can then take it directly as its `ease` string. The SVG
// path "M0,0,C{x1},{y1},{x2},{y2},1,1" is the exact same cubic Bézier a CSS
// cubic-bezier(x1,y1,x2,y2) timing function describes (start (0,0), end (1,1), same two
// control points) — this is how Dashboard.es.md's curves get reproduced exactly in GSAP.
function cubicBezierEase(name: string, x1: number, y1: number, x2: number, y2: number): string {
  CustomEase.create(name, `M0,0,C${x1},${y1},${x2},${y2},1,1`);
  return name;
}

// Dashboard.es.md § 4.2 — period toggle pill slide.
export const EASE_TOGGLE = cubicBezierEase("sm-toggle", 0.3, 1.4, 0.45, 1);
// § 5 — card flip (click, or the cascade on period change).
export const EASE_CARD_FLIP = cubicBezierEase("sm-card-flip", 0.3, 1.25, 0.45, 1);
// § 4.6 — wallet hover (card + everything beneath it sliding down to peek out).
export const EASE_WALLET_HOVER = cubicBezierEase("sm-wallet-hover", 0.3, 1.35, 0.45, 1);

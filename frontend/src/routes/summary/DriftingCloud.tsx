// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { CSSProperties } from "react";

import styles from "./DriftingCloud.module.css";

interface DriftingCloudProps {
  w: number;
  left: number;
  top: number;
  opacity: number;
  duration: number;
  delay: number;
  shadow: string;
  driftPx: number;
}

// lib/cardSkins.ts § CIELO_SKIN.clouds — three circles plus an oval base, per the design's own
// formula (h = 0.62w, each piece a fraction of w/h), so a single `w` fully determines the shape.
export default function DriftingCloud({ w, left, top, opacity, duration, delay, shadow, driftPx }: DriftingCloudProps) {
  const h = Math.round(w * 0.62);
  const circle = (cx: number, cy: number, r: number) =>
    `radial-gradient(circle ${r}px at ${cx}px ${cy}px, #FFFFFF 0%, #FFFFFF 97%, rgba(255,255,255,0) 100%)`;
  const background = [
    circle(Math.round(w * 0.3), Math.round(h * 0.62), Math.round(w * 0.2)),
    circle(Math.round(w * 0.52), Math.round(h * 0.45), Math.round(w * 0.25)),
    circle(Math.round(w * 0.74), Math.round(h * 0.62), Math.round(w * 0.18)),
    `radial-gradient(ellipse ${Math.round(w * 0.42)}px ${Math.round(h * 0.2)}px at 50% ${Math.round(h * 0.78)}px, #FFFFFF 0%, #FFFFFF 97%, rgba(255,255,255,0) 100%)`,
  ].join(", ");

  return (
    <div
      className={styles.cloud}
      aria-hidden="true"
      style={
        {
          left,
          top,
          width: w,
          height: h,
          opacity,
          background,
          filter: shadow,
          "--drift": driftPx,
          animationDuration: `${duration}s`,
          animationDelay: `${delay}s`,
        } as CSSProperties
      }
    />
  );
}

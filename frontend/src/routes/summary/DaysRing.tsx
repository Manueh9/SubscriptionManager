// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useRef } from "react";
import gsap from "gsap";

import DialTicks from "./DialTicks";
import styles from "./DaysRing.module.css";

const SIZE = 98;
const STROKE = 7;
const RADIUS = SIZE / 2 - STROKE / 2;
const CENTER = SIZE / 2;
const CIRCUMFERENCE = 2 * Math.PI * RADIUS;

interface DaysRingProps {
  progress: number;
  days: number;
  accentColor: string;
  /** Card skins (lib/cardSkins.ts) that can't tint the ring with their own accent color — e.g.
   * Netflix's red velvet or Spotify's vinyl label, where a flat accent-colored ring wouldn't
   * read — override these. `discBackground` is a CSS `background` (solid color or gradient, e.g.
   * Spotify's green label), rendered as a plain div behind the ring so it isn't limited to what
   * an SVG `fill` attribute accepts. */
  trackColor?: string;
  discBackground?: string;
  /** The disc's own shadow (e.g. HBO Max's "mando" relief), separate from `glow` (which shadows
   * the whole wrapper, used for a soft halo around the ring instead). */
  discShadow?: string;
  glow?: string;
  numberColor?: string;
  unitColor?: string;
  /** HBO Max's "Televisor" skin only — the channel-dial ring of tick marks around the ring. */
  ticks?: { count: number; color: string; outset: number };
}

// Dashboard.es.md § 4.7's "anillo de días": progress is `cycleProgress` straight from the API
// (spec 12.3 — the backend already applies the 4% floor, ChargeCycleCalculator.cs), drawn as a
// stroked circle rotated so 0% starts at 12 o'clock and fills clockwise ("empieza a las 12 y
// gira en sentido horario", same rule as the donut in B2).
export default function DaysRing({
  progress,
  days,
  accentColor,
  trackColor = "rgba(255, 255, 255, 0.16)",
  discBackground = "rgba(8, 9, 12, 0.62)",
  discShadow,
  glow,
  numberColor,
  unitColor,
  ticks,
}: DaysRingProps) {
  const arcRef = useRef<SVGCircleElement>(null);

  useEffect(() => {
    const arc = arcRef.current;
    if (!arc) return;
    const targetOffset = CIRCUMFERENCE * (1 - progress);

    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      gsap.set(arc, { strokeDashoffset: targetOffset });
      return;
    }

    const tween = gsap.fromTo(
      arc,
      { strokeDashoffset: CIRCUMFERENCE },
      { strokeDashoffset: targetOffset, duration: 0.9, ease: "power2.out" },
    );
    return () => {
      tween.kill();
    };
  }, [progress]);

  return (
    <div className={styles.wrapper} style={glow ? { boxShadow: glow } : undefined}>
      {ticks && <DialTicks count={ticks.count} color={ticks.color} outset={ticks.outset} />}
      <div className={styles.disc} style={{ background: discBackground, boxShadow: discShadow }} />
      <svg width={SIZE} height={SIZE} className={styles.svg}>
        <circle cx={CENTER} cy={CENTER} r={RADIUS} fill="none" stroke={trackColor} strokeWidth={STROKE} />
        <circle
          ref={arcRef}
          cx={CENTER}
          cy={CENTER}
          r={RADIUS}
          fill="none"
          stroke={accentColor}
          strokeWidth={STROKE}
          strokeLinecap="round"
          strokeDasharray={CIRCUMFERENCE}
          transform={`rotate(-90 ${CENTER} ${CENTER})`}
        />
      </svg>
      <div className={styles.center}>
        <span className={`${styles.days} tabular-nums`} style={numberColor ? { color: numberColor } : undefined}>
          {days}
        </span>
        <span className={styles.label} style={unitColor ? { color: unitColor } : undefined}>
          {days === 1 ? "día" : "días"}
        </span>
      </div>
    </div>
  );
}

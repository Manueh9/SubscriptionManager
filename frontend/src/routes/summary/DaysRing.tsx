// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useRef } from "react";
import gsap from "gsap";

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
   * Netflix's red velvet, where a red ring wouldn't read — override these three. */
  trackColor?: string;
  discFill?: string;
  glow?: string;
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
  discFill = "rgba(8, 9, 12, 0.62)",
  glow,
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
      <svg width={SIZE} height={SIZE} className={styles.svg}>
        <circle
          cx={CENTER}
          cy={CENTER}
          r={RADIUS}
          fill={discFill}
          stroke={trackColor}
          strokeWidth={STROKE}
        />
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
        <span className={`${styles.days} tabular-nums`}>{days}</span>
        <span className={styles.label}>días</span>
      </div>
    </div>
  );
}

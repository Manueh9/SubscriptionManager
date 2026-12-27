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
}

// Dashboard.es.md § 4.7's "anillo de días": progress is `cycleProgress` straight from the API
// (spec 12.3 — the backend already applies the 4% floor, ChargeCycleCalculator.cs), drawn as a
// stroked circle rotated so 0% starts at 12 o'clock and fills clockwise ("empieza a las 12 y
// gira en sentido horario", same rule as the donut in B2).
export default function DaysRing({ progress, days, accentColor }: DaysRingProps) {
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
    <div className={styles.wrapper}>
      <svg width={SIZE} height={SIZE} className={styles.svg}>
        <circle
          cx={CENTER}
          cy={CENTER}
          r={RADIUS}
          fill="rgba(8, 9, 12, 0.62)"
          stroke="rgba(255, 255, 255, 0.16)"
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

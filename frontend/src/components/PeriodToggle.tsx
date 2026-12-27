// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useRef } from "react";
import gsap from "gsap";

import { EASE_TOGGLE } from "../lib/easing";
import styles from "./PeriodToggle.module.css";

export type Period = "month" | "year";

interface PeriodToggleProps {
  value: Period;
  onChange: (period: Period) => void;
}

// Dashboard.es.md § 4.2: a pill slides under the active option, 0.55s with a small bounce.
export default function PeriodToggle({ value, onChange }: PeriodToggleProps) {
  const pillRef = useRef<HTMLDivElement>(null);
  const isFirstRender = useRef(true);

  useEffect(() => {
    const pill = pillRef.current;
    if (!pill) return;

    const x = value === "year" ? "100%" : "0%";
    const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

    if (reducedMotion || isFirstRender.current) {
      gsap.set(pill, { x });
    } else {
      gsap.to(pill, { x, duration: 0.55, ease: EASE_TOGGLE });
    }
    isFirstRender.current = false;
  }, [value]);

  return (
    <div className={styles.toggle} role="group" aria-label="Periodo">
      <div ref={pillRef} className={styles.pill} aria-hidden="true" />
      <button
        type="button"
        className={styles.option}
        aria-pressed={value === "month"}
        onClick={() => onChange("month")}
      >
        Al mes
      </button>
      <button
        type="button"
        className={styles.option}
        aria-pressed={value === "year"}
        onClick={() => onChange("year")}
      >
        Al año
      </button>
    </div>
  );
}

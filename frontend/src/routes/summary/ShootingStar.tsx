// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { CSSProperties } from "react";

import styles from "./ShootingStar.module.css";

interface ShootingStarProps {
  left: number;
  top: number;
  angle: number;
  travel: number;
  tail: number;
  delay: number;
  dust: number;
  cycleSeconds: number;
}

// lib/cardSkins.ts § NOCHE_SKIN.shootingStars — a star crossing in a straight line (never a
// curved arc, to stay clear of any Disney brand mark) and leaving a trail of dust sparks that
// light up one by one as the head passes their spot along the path, then fade — they don't
// travel with the head, they're fixed points in time along it.
export default function ShootingStar({ left, top, angle, travel, tail, delay, dust, cycleSeconds }: ShootingStarProps) {
  const dustSparks = Array.from({ length: dust }, (_, i) => {
    const t = dust === 1 ? 0.5 : 0.25 + (i / (dust - 1)) * (0.9 - 0.25);
    return {
      key: i,
      position: t * travel,
      size: i % 2 === 0 ? 10 : 7,
      offsetY: i % 2 === 0 ? -3 : 4,
      sparkDelay: delay + t * 0.2 * cycleSeconds,
    };
  });

  return (
    <div className={styles.wrap} aria-hidden="true" style={{ left, top, transform: `rotate(${angle}deg)` }}>
      <div
        className={styles.motion}
        style={{ "--travel": travel, animationDelay: `${delay}s`, animationDuration: `${cycleSeconds}s` } as CSSProperties}
      >
        <div className={styles.trail} style={{ width: tail, left: -tail }}>
          <div className={styles.head} />
        </div>
      </div>
      {dustSparks.map((spark) => (
        <div
          key={spark.key}
          className={styles.dust}
          style={{
            left: spark.position,
            top: spark.offsetY,
            width: spark.size,
            height: spark.size,
            animationDelay: `${spark.sparkDelay}s`,
            animationDuration: `${cycleSeconds}s`,
          }}
        />
      ))}
    </div>
  );
}

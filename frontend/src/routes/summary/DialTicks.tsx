// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import styles from "./DialTicks.module.css";

interface DialTicksProps {
  count: number;
  color: string;
  outset: number;
}

// lib/cardSkins.ts § TELEVISOR_SKIN.dial — HBO Max's channel-dial ring of tick marks (§5's
// "mando de los canales"), used both inside DaysRing (front) and standalone on the back-face
// label (§7, where the dial has no progress arc, just the ×N multiplier).
export default function DialTicks({ count, color, outset }: DialTicksProps) {
  const period = 360 / count;
  return (
    <div
      aria-hidden="true"
      className={styles.ticks}
      style={{
        inset: -outset,
        background: `repeating-conic-gradient(from 0deg, ${color} 0deg 1.4deg, rgba(255,255,255,0) 1.4deg ${period}deg)`,
      }}
    />
  );
}

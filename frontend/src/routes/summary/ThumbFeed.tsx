// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { CSSProperties } from "react";

import { MINIATURAS_SKIN } from "../../lib/cardSkins";
import styles from "./ThumbFeed.module.css";

const { feed } = MINIATURAS_SKIN;
// Painted twice back to back — the grid scrolls up by exactly half its height and loops, so
// the seam between the two copies never shows (§5.1's own note on why this needs no randomness).
const THUMBS = [...feed.thumbs, ...feed.thumbs];

function Thumb({ g, d, w }: { g: number; d: string; w?: number }) {
  const [a, b] = feed.palette[g];
  return (
    <div
      className={styles.thumb}
      style={{ width: feed.thumbW, height: feed.thumbH, borderRadius: feed.radius, background: `linear-gradient(135deg, ${a}, ${b})` }}
    >
      <span className={styles.duration}>{d}</span>
      {w !== undefined && <span className={styles.watched} style={{ width: `${w}%` }} />}
    </div>
  );
}

// lib/cardSkins.ts § MINIATURAS_SKIN.feed — YouTube Premium's tilted, slowly-scrolling
// thumbnail grid plus the darkening veil on top of it. Reused unchanged on both faces.
export default function ThumbFeed() {
  return (
    <>
      <div
        className={styles.marco}
        aria-hidden="true"
        style={{
          left: feed.left,
          top: feed.top,
          width: feed.width,
          height: feed.height,
          transform: `rotate(${feed.rotate}deg)`,
        }}
      >
        <div
          className={styles.grid}
          style={
            {
              gridTemplateColumns: `repeat(${feed.columns}, ${feed.thumbW}px)`,
              gap: feed.gap,
              paddingBottom: feed.gap,
              animationDuration: `${feed.seconds}s`,
            } as CSSProperties
          }
        >
          {THUMBS.map((t, i) => (
            <Thumb key={i} g={t.g} d={t.d} w={"w" in t ? t.w : undefined} />
          ))}
        </div>
      </div>
      <div className={styles.veil} aria-hidden="true" style={{ background: feed.veil }} />
    </>
  );
}

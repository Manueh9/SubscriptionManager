// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { CSSProperties } from "react";

import { FILMIN_POSTERS, MURO_SKIN } from "../../lib/cardSkins";
import styles from "./PosterWall.module.css";

const { wall } = MURO_SKIN;

// §5.1's own ordering rule — row/col both 0-based, so no two posters repeat vertically. The
// grid is painted twice back to back (same 28 posters both times) so the 50%-height scroll
// loops with no visible seam; see ThumbFeed/NightSky for the same trick.
function buildGrid() {
  const base = Array.from({ length: wall.rows * wall.columns }, (_, i) => {
    const row = Math.floor(i / wall.columns);
    const col = i % wall.columns;
    return FILMIN_POSTERS[(row * 3 + col) % FILMIN_POSTERS.length];
  });
  return [...base, ...base];
}

const GRID = buildGrid();

function Poster({ poster }: { poster: (typeof FILMIN_POSTERS)[number] }) {
  const isAnton = poster.font === "anton";
  const fontSize = isAnton ? (poster.title.length > 6 ? 13 : 18) : 19;

  return (
    <div
      className={styles.poster}
      style={{ width: wall.posterW, height: wall.posterH, borderRadius: wall.radius, background: poster.bg }}
    >
      <div className={styles.creditTop} style={{ background: poster.ink }} />
      {poster.deco === "sun" && <div className={styles.decoSun} style={{ background: poster.ink }} />}
      {poster.deco === "band" && <div className={styles.decoBand} style={{ background: poster.ink }} />}
      {poster.deco === "line" && <div className={styles.decoLine} style={{ background: poster.ink }} />}
      <p
        className={`${styles.title} ${isAnton ? styles.titleAnton : styles.titleFraunces}`}
        style={{ color: poster.ink, fontSize: isAnton ? fontSize : undefined }}
      >
        {poster.title}
      </p>
      <div className={styles.creditBottom} style={{ background: poster.ink }} />
    </div>
  );
}

// lib/cardSkins.ts § MURO_SKIN.wall — Filmin's slowly-scrolling, tilted poster wall. All 56
// posters are painted once; only the grid's own `transform` animates (§10's own note on cost).
export default function PosterWall() {
  return (
    <div
      className={styles.frame}
      aria-hidden="true"
      style={{ left: wall.left, top: wall.top, width: wall.width, height: wall.height, transform: `rotate(${wall.rotate}deg)` }}
    >
      <div
        className={styles.grid}
        style={
          {
            gridTemplateColumns: `repeat(${wall.columns}, ${wall.posterW}px)`,
            gap: wall.gap,
            paddingBottom: wall.gap,
            animationDuration: `${wall.seconds}s`,
          } as CSSProperties
        }
      >
        {GRID.map((poster, i) => (
          <Poster key={i} poster={poster} />
        ))}
      </div>
    </div>
  );
}

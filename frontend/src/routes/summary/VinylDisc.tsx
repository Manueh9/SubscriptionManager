// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import styles from "./VinylDisc.module.css";

interface VinylDiscProps {
  size: number;
  left: number;
  top: number;
  background: string;
  shadow: string;
  secondsPerTurn: number;
}

// lib/cardSkins.ts § VINILO_SKIN.disc — Spotify's spinning record, peeking out from behind the
// days ring (which doubles as its label) and clipped by the card's own `overflow: hidden`. A
// plain CSS animation (not GSAP) since it's an indefinite constant-speed loop, not something
// driven by app state — `prefers-reduced-motion` turns it off in the stylesheet itself.
export default function VinylDisc({ size, left, top, background, shadow, secondsPerTurn }: VinylDiscProps) {
  return (
    <div
      className={styles.disc}
      aria-hidden="true"
      style={{
        width: size,
        height: size,
        left,
        top,
        background,
        boxShadow: shadow,
        animationDuration: `${secondsPerTurn}s`,
      }}
    />
  );
}

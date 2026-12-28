// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { CSSProperties } from "react";

import { NOCHE_SKIN } from "../../lib/cardSkins";
import styles from "./NightSky.module.css";
import ShootingStar from "./ShootingStar";

function Fireworks() {
  return (
    <>
      {NOCHE_SKIN.fireworks.map((f, i) => (
        <div
          key={i}
          aria-hidden="true"
          className={styles.firework}
          style={
            {
              left: f.cx - f.size / 2,
              top: f.cy - f.size / 2,
              width: f.size,
              height: f.size,
              "--rgb": f.rgb,
              animationDelay: `${f.delay}s`,
            } as CSSProperties
          }
        />
      ))}
    </>
  );
}

function Twinkles() {
  return (
    <>
      {NOCHE_SKIN.twinkles.map((t, i) => (
        <div
          key={i}
          aria-hidden="true"
          className={styles.twinkle}
          style={{ left: t.left, top: t.top, width: t.size, height: t.size, animationDelay: `${t.delay}s` }}
        />
      ))}
    </>
  );
}

// lib/cardSkins.ts § NOCHE_SKIN — Disney+'s own decorative layer: twinkling stars, fireworks
// that bloom and fade on a 9s cycle, and shooting stars on a 6s cycle. All `aria-hidden`, all
// CSS-driven (only `transform`/`opacity`), painted behind the card's own content.
export default function NightSky() {
  return (
    <>
      <Fireworks />
      <Twinkles />
      {NOCHE_SKIN.shootingStars.map((s, i) => (
        <ShootingStar key={i} {...s} cycleSeconds={NOCHE_SKIN.shootingCycle} />
      ))}
    </>
  );
}

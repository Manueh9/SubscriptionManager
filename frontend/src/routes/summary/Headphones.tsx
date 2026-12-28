// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { AURICULARES_SKIN } from "../../lib/cardSkins";
import styles from "./Headphones.module.css";

const { headband, leftCup, waves, waveColor } = AURICULARES_SKIN;

// lib/cardSkins.ts § AURICULARES_SKIN — Audible's headphones: the headband arc (behind
// everything), the decorative left earcup, and the sound waves between the cups. The right
// "cup" is just the card's own DaysRing, styled to match from SubscriptionCard.tsx.
export default function Headphones() {
  return (
    <>
      <svg width="410" height="256" viewBox="0 0 410 256" className={styles.headband} aria-hidden="true">
        <path d={headband.path} fill="none" stroke={headband.color} strokeWidth={headband.width} strokeLinecap="round" />
        <path
          d={headband.path}
          fill="none"
          stroke={headband.edge}
          strokeWidth={2}
          strokeLinecap="round"
          transform="translate(0,-5)"
        />
        <rect x={66} y={58} width={14} height={14} rx={3} fill={headband.yoke} />
        <rect x={330} y={58} width={14} height={14} rx={3} fill={headband.yoke} />
      </svg>

      <div
        className={styles.cupBody}
        aria-hidden="true"
        style={{
          left: leftCup.left,
          top: leftCup.top,
          width: leftCup.size,
          height: leftCup.size,
          background: leftCup.body,
          boxShadow: leftCup.bodyShadow,
        }}
      />
      <div
        className={styles.cupRing}
        aria-hidden="true"
        style={{
          left: leftCup.left,
          top: leftCup.top,
          width: leftCup.size,
          height: leftCup.size,
          border: `${leftCup.ringWidth}px solid ${leftCup.ringColor}`,
          boxShadow: leftCup.ringGlow,
          animationDuration: `${leftCup.pulseSeconds}s`,
        }}
      />
      <div
        className={styles.cupGrille}
        aria-hidden="true"
        style={{
          left: leftCup.left + leftCup.size / 2 - 24,
          top: leftCup.top + leftCup.size / 2 - 24,
          width: 48,
          height: 48,
          background: leftCup.grille,
        }}
      />

      {waves.map((wave) => (
        <div
          key={wave.cx}
          className={styles.wave}
          aria-hidden="true"
          style={{
            left: wave.cx - wave.size / 2,
            top: 113 - wave.size / 2,
            width: wave.size,
            height: wave.size,
            borderRightColor: waveColor,
            animationDelay: `${wave.delay}s`,
          }}
        />
      ))}
    </>
  );
}

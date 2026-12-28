// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import styles from "./SportsCycle.module.css";

function PitchScene() {
  return (
    <div className={`${styles.scene} ${styles.pitch}`} aria-hidden="true">
      <div className={styles.lines}>
        <div className={styles.touchline} />
        <div className={styles.halfway} />
        <div className={styles.centerCircle} />
        <div className={styles.penaltyArea} />
        <div className={styles.goalArea} />
        <div className={styles.penaltySpot} />
        <div className={styles.penaltyArc} />
      </div>
      <div className={styles.ball} />
    </div>
  );
}

function CourtScene() {
  return (
    <div className={`${styles.scene} ${styles.court}`} aria-hidden="true">
      <div className={styles.lines}>
        <div className={styles.paint} />
        <div className={styles.courtTouchline} />
        <div className={styles.courtHalfway} />
        <div className={styles.courtCenterCircle} />
        <div className={styles.freeThrowArc} />
        <div className={styles.threePoint} />
      </div>
      <div className={styles.backboard} />
      <div className={styles.hoop} />
      <div className={styles.basketball} />
    </div>
  );
}

function TrackScene() {
  return (
    <div className={`${styles.scene} ${styles.track}`} aria-hidden="true">
      <div className={styles.straightAsphalt} />
      <div className={styles.straightGrass} />
      <div className={styles.lines}>
        <div className={styles.curveKerb} />
        <div className={styles.topKerb} />
        <div className={styles.bottomKerb} />
        <div className={styles.curveOuterLimit} />
        <div className={styles.bottomOuterLimit} />
      </div>
      <div className={styles.tyreWall} />
      <div className={styles.tyreWallLine} />
      <div className={styles.carFrame}>
        <div className={styles.car} />
      </div>
    </div>
  );
}

// lib/cardSkins.ts — DAZN's "Multideporte" skin. A 12s loop through three scenes (pitch, court,
// track), each revealed by a lime wipe crossing left to right; all five of the cycle's 12s
// animations (the two balls, the court/track reveals, and the wipe) are declared here as plain
// parallel CSS animations on elements that mount together, so they start in sync without any
// JS coordination — see §6's own note on why that matters.
export default function SportsCycle() {
  return (
    <>
      <PitchScene />
      <CourtScene />
      <TrackScene />
      <div className={styles.wipe} aria-hidden="true" />
      <div className={styles.veil} aria-hidden="true" />
    </>
  );
}

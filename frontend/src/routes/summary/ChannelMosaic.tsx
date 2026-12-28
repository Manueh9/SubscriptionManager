// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { MOSAICO_SKIN } from "../../lib/cardSkins";
import styles from "./ChannelMosaic.module.css";

const { mosaic } = MOSAICO_SKIN;

const SCENE_CLASS: Record<string, string> = {
  futbol: styles.futbol,
  cine: styles.cine,
  series: styles.series,
  tenis: styles.tenis,
};

// lib/cardSkins.ts § MOVISTAR_SCREENS — the four always-on channel screens plus the zapping
// frame that jumps between them (pure CSS `transform` animation, ChannelMosaic.module.css).
// None of it is clickable (§8: "las pantallas no se pueden pulsar") — it's all `aria-hidden`.
export default function ChannelMosaic() {
  return (
    <>
      {mosaic.screens.map((screen) => (
        <div
          key={screen.scene}
          className={`${styles.screen} ${SCENE_CLASS[screen.scene]}`}
          aria-hidden="true"
          style={{ left: screen.x, top: screen.y, width: mosaic.screenW, height: mosaic.screenH }}
        >
          <span className={styles.label}>{screen.label}</span>
        </div>
      ))}
      <div className={styles.frame} aria-hidden="true" />
    </>
  );
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import estaticaUrl from "../../assets/skins/estatica.png";
import styles from "./TvScreen.module.css";

// lib/cardSkins.ts § TELEVISOR_SKIN.tv — HBO Max's tube TV, five layers back to front: static
// noise (jumping to a new tiled position every 0.06s via `steps(1, end)`, not sliding smoothly,
// so it reads as real analog noise), scanlines, a rolling brightness bar, a vignette, and the
// glass's own inner shadow/highlight.
export default function TvScreen() {
  return (
    <div className={styles.tv} aria-hidden="true">
      <div className={styles.noise} style={{ backgroundImage: `url(${estaticaUrl})` }} />
      <div className={styles.scanlines} />
      <div className={styles.bar} />
      <div className={styles.vignette} />
      <div className={styles.glass} />
    </div>
  );
}

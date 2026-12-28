// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { CAJA_SKIN } from "../../lib/cardSkins";
import styles from "./PackingTape.module.css";

const SEPARATOR = "  ·  ";
// §5.1 — the label repeated six times, plus a trailing separator, clipped on the right.
const TAPE_TEXT = Array(CAJA_SKIN.tape.repeat).fill(CAJA_SKIN.tape.text).join(SEPARATOR) + SEPARATOR;

// lib/cardSkins.ts § CAJA_SKIN.tape — the blue packing tape crossing the card, behind the ring.
// Purely decorative; its repeated text is never meant to be read by assistive tech.
export default function PackingTape() {
  return (
    <div
      className={styles.tape}
      aria-hidden="true"
      style={{ top: CAJA_SKIN.tape.top, height: CAJA_SKIN.tape.height, background: `${CAJA_SKIN.tape.gloss}, ${CAJA_SKIN.tape.color}` }}
    >
      <span className={styles.text} style={{ color: CAJA_SKIN.tape.textColor }}>
        {TAPE_TEXT}
      </span>
    </div>
  );
}

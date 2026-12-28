// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { CSSProperties } from "react";

import { ALMACENAMIENTO_SKIN } from "../../lib/cardSkins";
import styles from "./StorageBar.module.css";

const { storage } = ALMACENAMIENTO_SKIN;

// lib/cardSkins.ts § GOOGLE_ONE_STORAGE — Google One's storage-split bar and legend. Always
// the same fixed proportions (§5.1's own note: the app has no idea how much storage anyone
// actually uses), front face only; the back face shows "Coste anual" in this same spot instead.
export default function StorageBar() {
  return (
    <>
      <div
        className={styles.bar}
        aria-hidden="true"
        style={{ left: storage.left, top: storage.top, width: storage.width, height: storage.height, gap: storage.gap }}
      >
        {storage.segments.map((segment, i) => (
          <div
            key={segment.name ?? "free"}
            className={segment.name ? `${styles.segment} ${styles.grow}` : styles.segment}
            style={
              {
                flex: `${segment.share} 1 0`,
                borderRadius: storage.radius,
                background: segment.color,
                ...(segment.name
                  ? {
                      animationDuration: `${storage.growSeconds}s`,
                      animationDelay: `${storage.firstDelay + i * storage.stagger}s`,
                    }
                  : {}),
              } as CSSProperties
            }
          />
        ))}
      </div>
      <div
        className={styles.legend}
        aria-hidden="true"
        style={{ left: storage.left, top: storage.legendTop, gap: storage.legendGap, color: storage.legendColor }}
      >
        {storage.segments
          .filter((segment) => segment.name)
          .map((segment) => (
            <span key={segment.name} className={styles.legendItem}>
              <span className={styles.dot} style={{ background: segment.color }} />
              {segment.name}
            </span>
          ))}
      </div>
    </>
  );
}

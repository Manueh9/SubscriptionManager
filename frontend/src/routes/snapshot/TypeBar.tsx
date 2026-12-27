// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { ExpenseSummaryByKind } from "../../api/types";
import { chartPalette, rgbToCss } from "../../lib/colors";
import { formatCurrency } from "../../lib/format";
import { kindLabel } from "../../lib/kind";
import styles from "./TypeBar.module.css";

interface TypeBarProps {
  byKind: ExpenseSummaryByKind[];
}

// Spec 12.1 item 3: "barra por tipo" — one plain segmented bar, not B2's two-ring donut (this
// screen is a quick snapshot, not an interactive breakdown — no hover here). Reuses B2's exact
// palette so the same kind always gets the same color across both screens.
export default function TypeBar({ byKind }: TypeBarProps) {
  if (byKind.length === 0) return null;

  const total = byKind.reduce((sum, kind) => sum + kind.annual, 0);
  const palette = chartPalette(byKind.length);

  return (
    <div className={styles.wrapper}>
      <div className={styles.bar}>
        {byKind.map((kind, index) => (
          <div
            key={kind.kind}
            style={{ width: `${total > 0 ? (kind.annual / total) * 100 : 0}%`, background: rgbToCss(palette[index]) }}
          />
        ))}
      </div>
      <ul className={styles.legend}>
        {byKind.map((kind, index) => (
          <li key={kind.kind} className={styles.legendItem}>
            <span className={styles.legendDot} style={{ background: rgbToCss(palette[index]) }} />
            <span className={styles.legendName}>{kindLabel(kind.kind)}</span>
            <span className={`${styles.legendAmount} tabular-nums`}>{formatCurrency(kind.annual)}</span>
          </li>
        ))}
      </ul>
    </div>
  );
}

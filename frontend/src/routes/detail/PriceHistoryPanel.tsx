// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { PriceChange, PriceHistoryPoint } from "../../api/types";
import { formatCurrency, formatSignedPercent } from "../../lib/format";
import styles from "./PriceHistoryPanel.module.css";
import PriceHistoryChart from "./PriceHistoryChart";

interface PriceHistoryPanelProps {
  priceChange: PriceChange | null;
  totalPaid: number;
  series: PriceHistoryPoint[];
  accentColor: string;
}

// Spec 12.1 item 5: "Panel de historial de precio (solo si hay cobros o historial), con '+X %'
// y 'Llevas pagados'." Rendered by the caller only when there's actually a series to show.
export default function PriceHistoryPanel({ priceChange, totalPaid, series, accentColor }: PriceHistoryPanelProps) {
  return (
    <div className={styles.panel}>
      <p className={`${styles.title} label`}>Historial de precio</p>
      <div className={styles.stats}>
        {priceChange && (
          <div className={styles.stat}>
            <p
              className={`${styles.statValue} tabular-nums ${priceChange.percent >= 0 ? styles.statValuePositive : styles.statValueNegative}`}
            >
              {formatSignedPercent(priceChange.percent)}
            </p>
            <p className={styles.statLabel}>
              {formatCurrency(priceChange.from)} → {formatCurrency(priceChange.to)}
            </p>
          </div>
        )}
        <div className={styles.stat}>
          <p className={`${styles.statValue} tabular-nums`}>{formatCurrency(totalPaid)}</p>
          <p className={styles.statLabel}>Llevas pagados</p>
        </div>
      </div>
      {series.length > 0 && <PriceHistoryChart points={series} accentColor={accentColor} />}
    </div>
  );
}

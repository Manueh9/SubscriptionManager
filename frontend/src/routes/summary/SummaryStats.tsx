// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { formatCurrency } from "../../lib/format";
import styles from "./SummaryStats.module.css";

interface SummaryStatsProps {
  activeCount: number;
  next30DaysTotal: number;
  monthlyToSetAside: number;
}

// Dashboard.es.md § 4.4, with spec 12.1's own list of three (not period-dependent, unlike
// the big total above them): active count, next-30-days total, monthly set-aside.
export default function SummaryStats({
  activeCount,
  next30DaysTotal,
  monthlyToSetAside,
}: SummaryStatsProps) {
  return (
    <div className={styles.stats}>
      <div>
        <p className={`${styles.figure} tabular-nums`}>{activeCount}</p>
        <p className={styles.label}>activos</p>
      </div>
      <div>
        <p className={`${styles.figure} tabular-nums`}>{formatCurrency(next30DaysTotal)}</p>
        <p className={styles.label}>próximos 30 días</p>
      </div>
      <div>
        <p className={`${styles.figure} tabular-nums`}>{formatCurrency(monthlyToSetAside)}</p>
        <p className={styles.label}>a apartar al mes</p>
      </div>
    </div>
  );
}

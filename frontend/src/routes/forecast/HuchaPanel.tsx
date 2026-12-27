// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { Hucha } from "../../api/types";
import { formatCurrency, formatShortDate } from "../../lib/format";
import styles from "./ForecastPanels.module.css";

interface HuchaPanelProps {
  hucha: Hucha;
}

// Spec 12.1 item 6: "Hucha con 'deberías llevar apartados'". The headline figure isn't a field
// the API returns directly — it's the sum of every item's own shouldHaveSaved (spec 5.9).
export default function HuchaPanel({ hucha }: HuchaPanelProps) {
  const totalShouldHaveSaved = hucha.items.reduce((sum, item) => sum + item.shouldHaveSaved, 0);

  return (
    <div className={styles.panel}>
      <p className="label">Hucha</p>
      <p className={`${styles.headline} tabular-nums`}>{formatCurrency(totalShouldHaveSaved)}</p>
      <p className={styles.caption}>deberías llevar apartados</p>
      <p className={`${styles.secondary} tabular-nums`}>{formatCurrency(hucha.monthlyAmount)} a apartar cada mes</p>
      {hucha.items.length > 0 && (
        <ul className={styles.items}>
          {hucha.items.map((item) => (
            <li key={item.expenseId} className={styles.item}>
              <div>
                <p className={styles.itemName}>{item.name}</p>
                <p className={styles.itemDate}>
                  próximo cobro {formatShortDate(item.nextDate)} · {formatCurrency(item.nextAmount)}
                </p>
              </div>
              <div className={styles.itemRight}>
                <p className={`${styles.itemShouldHaveSaved} tabular-nums`}>{formatCurrency(item.shouldHaveSaved)}</p>
                <p className={`${styles.itemMonthlyShare} tabular-nums`}>{formatCurrency(item.monthlyShare)}/mes</p>
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

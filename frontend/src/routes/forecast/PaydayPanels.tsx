// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { PeriodTotal } from "../../api/types";
import { formatCurrency, formatShortDate } from "../../lib/format";
import styles from "./ForecastPanels.module.css";

interface PaydayPanelsProps {
  beforeNextPayday: PeriodTotal;
  betweenPaydays: PeriodTotal;
}

// Spec 12.1 item 6 + 5.8: shown only once a payday is configured (Forecast.tsx renders
// PaydaySetup instead when it isn't) — "antes de la próxima nómina" is explicitly asked for;
// "entre nóminas" is its natural complement, already computed by the same endpoint.
export default function PaydayPanels({ beforeNextPayday, betweenPaydays }: PaydayPanelsProps) {
  return (
    <div className={styles.row}>
      <div className={styles.panel}>
        <p className="label">Antes de la próxima nómina</p>
        <p className={`${styles.headline} tabular-nums`}>{formatCurrency(beforeNextPayday.total)}</p>
        <p className={styles.secondary}>
          {beforeNextPayday.count} cobro{beforeNextPayday.count === 1 ? "" : "s"} hasta el{" "}
          {formatShortDate(beforeNextPayday.until!)}
        </p>
      </div>
      <div className={styles.panel}>
        <p className="label">Entre nóminas</p>
        <p className={`${styles.headline} tabular-nums`}>{formatCurrency(betweenPaydays.total)}</p>
        <p className={styles.secondary}>
          {betweenPaydays.count} cobro{betweenPaydays.count === 1 ? "" : "s"} · {formatShortDate(betweenPaydays.from!)} –{" "}
          {formatShortDate(betweenPaydays.to!)}
          {betweenPaydays.includesExtraPay ? " · incluye paga extra" : ""}
        </p>
      </div>
    </div>
  );
}

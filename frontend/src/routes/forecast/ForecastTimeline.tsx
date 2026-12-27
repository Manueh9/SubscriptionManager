// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { ForecastMonth, Payday } from "../../api/types";
import { daysBetween } from "../../lib/dateMath";
import { formatCurrency, formatShortDate } from "../../lib/format";
import styles from "./ForecastTimeline.module.css";

const MONTH_ABBR = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

interface ForecastTimelineProps {
  months: ForecastMonth[];
  paydays: Payday[] | null;
}

// Spec 12.1 item 6: "línea de 90 días con meses y nóminas". A proportional horizontal bar —
// each month's segment width matches its real share of the window, not an equal split, so a
// partial first/last month (spec 5.8's `isPartial`) reads visibly narrower.
export default function ForecastTimeline({ months, paydays }: ForecastTimelineProps) {
  if (months.length === 0) return null;

  const windowStart = months[0].from;
  const windowEnd = months[months.length - 1].to;
  const totalDays = daysBetween(windowStart, windowEnd) + 1;

  function leftPercent(date: string): number {
    return (daysBetween(windowStart, date) / totalDays) * 100;
  }

  return (
    <div className={styles.wrapper}>
      <p className="label">Línea de 90 días</p>
      <div className={styles.track}>
        {months.map((month) => {
          const left = leftPercent(month.from);
          const width = ((daysBetween(month.from, month.to) + 1) / totalDays) * 100;
          return (
            <div
              key={`${month.year}-${month.month}`}
              className={month.isMostExpensive ? styles.segmentHighlight : styles.segment}
              style={{ left: `${left}%`, width: `${width}%` }}
            >
              <span className={styles.segmentMonth}>{MONTH_ABBR[month.month - 1]}</span>
              <span className={`${styles.segmentTotal} tabular-nums`}>{formatCurrency(month.total)}</span>
            </div>
          );
        })}
        {paydays?.map((payday) => (
          <div
            key={payday.date}
            className={styles.payday}
            style={{ left: `${leftPercent(payday.date)}%` }}
            title={`Nómina${payday.isExtraPay ? " extra" : ""} · ${formatShortDate(payday.date)}`}
          >
            <span className={payday.isExtraPay ? styles.paydayDotExtra : styles.paydayDot} />
          </div>
        ))}
      </div>
    </div>
  );
}

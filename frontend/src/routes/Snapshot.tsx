// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useState } from "react";
import { Link } from "react-router";

import { getCalendarUrl } from "../api/calendar";
import { getSummary } from "../api/summary";
import type { Summary as SummaryData } from "../api/types";
import AnimatedAmount from "../components/AnimatedAmount";
import Header from "../components/Header";
import { formatCurrency, formatShortDate } from "../lib/format";
import styles from "./Snapshot.module.css";
import TypeBar from "./snapshot/TypeBar";

// Spec 12.1 item 3, "Tu foto" — not in the main nav (spec 12.3: "la navegación es Resumen y
// Previsión"), reached right after importing (Import's "Listo" step links here) as the
// prototype's own screen order has it (Importar → Tu foto → Resumen).
export default function Snapshot() {
  const [summary, setSummary] = useState<SummaryData | null>(null);

  useEffect(() => {
    let cancelled = false;
    getSummary().then((data) => {
      if (!cancelled) setSummary(data);
    });
    return () => {
      cancelled = true;
    };
  }, []);

  if (!summary) {
    return (
      <div className={styles.page}>
        <Header />
        <p className={styles.loading}>Cargando…</p>
      </div>
    );
  }

  const nextDeadline = summary.upcomingEvents
    .filter((event) => event.type === "CancellationDeadline")
    .sort((a, b) => (a.date < b.date ? -1 : 1))[0];

  return (
    <div className={styles.page}>
      <Header />
      <div className={styles.content}>
        <div className={styles.total}>
          <p className="label">Gasto anual</p>
          <p className={styles.figure}>
            <AnimatedAmount value={summary.annualTotal} />
            <span className={styles.currency}>€</span>
          </p>
        </div>

        <TypeBar byKind={summary.byKind} />

        <div className={styles.stats}>
          <div>
            <p className={`${styles.statFigure} tabular-nums`}>{formatCurrency(summary.next30Days.total)}</p>
            <p className={styles.statLabel}>próximos 30 días</p>
          </div>
          <div>
            <p className={`${styles.statFigure} tabular-nums`}>{nextDeadline ? formatShortDate(nextDeadline.date) : "—"}</p>
            <p className={styles.statLabel}>próxima fecha límite de baja</p>
          </div>
          <div>
            <p className={`${styles.statFigure} tabular-nums`}>{formatCurrency(summary.monthlyToSetAside)}</p>
            <p className={styles.statLabel}>a apartar cada mes</p>
          </div>
        </div>

        <div className={styles.actions}>
          <a className={styles.calendarLink} href={getCalendarUrl()}>
            Añadir los avisos a mi calendario
          </a>
          <Link to="/" className={styles.continueLink}>
            Ir al resumen
          </Link>
        </div>
      </div>
    </div>
  );
}

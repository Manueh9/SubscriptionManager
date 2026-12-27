// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { CancellationDeadline, NoticeUnit } from "../../api/types";
import { getExpenseCalendarUrl } from "../../api/expenses";
import { formatShortDate } from "../../lib/format";
import { noticeUnitLabel } from "../../lib/upcomingEvents";
import styles from "./DeadlinePanel.module.css";

interface DeadlinePanelProps {
  expenseId: number;
  deadline: CancellationDeadline;
  noticeAmount: number;
  noticeUnit: NoticeUnit;
}

// Spec 12.1 item 5: "Panel de fecha límite (solo si hay preaviso)". Rendered by the caller only
// when expense.cancellationDeadline is present (spec 5.4 — active, complete, with NoticeAmount
// + NoticeUnit set).
export default function DeadlinePanel({ expenseId, deadline, noticeAmount, noticeUnit }: DeadlinePanelProps) {
  return (
    <div className={styles.panel}>
      <p className={`${styles.title} label`}>Fecha límite de baja</p>
      <div className={styles.dateRow}>
        <p className={styles.date}>{formatShortDate(deadline.date)}</p>
        <span className={`${styles.daysLeft} tabular-nums`}>quedan {deadline.daysLeft} días</span>
      </div>
      <p className={styles.detail}>
        Preaviso de {noticeAmount} {noticeUnitLabel(noticeAmount, noticeUnit)} · se renueva el{" "}
        {formatShortDate(deadline.renewalDate)}
      </p>
      <a className={styles.calendarLink} href={getExpenseCalendarUrl(expenseId)}>
        Añadir el límite a mi calendario
      </a>
    </div>
  );
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { UpcomingEvent } from "../../api/types";
import { describeUpcomingEvent } from "../../lib/upcomingEvents";
import styles from "./UpcomingEventsList.module.css";

interface UpcomingEventsListProps {
  events: UpcomingEvent[];
}

// Spec 12.1 item 4's "Lo que vence pronto" — not in Dashboard.es.md, which predates it.
// Hidden entirely when empty: an undesigned empty state the spec doesn't cover (§ 6 lists it
// among the states "pendientes de definir al construir" — omitting the section is the
// simplest reading until a real design says otherwise).
export default function UpcomingEventsList({ events }: UpcomingEventsListProps) {
  if (events.length === 0) return null;

  return (
    <div className={styles.wrapper}>
      <p className="label">Lo que vence pronto</p>
      <ul className={styles.list}>
        {events.map((event) => {
          const { title, detail } = describeUpcomingEvent(event);
          return (
            <li key={`${event.expenseId}-${event.type}`} className={styles.item}>
              <span className={styles.dot} style={{ background: event.accentColor }} />
              <div className={styles.text}>
                <p className={styles.title}>{title}</p>
                {detail && <p className={styles.detail}>{detail}</p>}
              </div>
              <span className={`${styles.days} tabular-nums`}>{event.daysLeft} d</span>
            </li>
          );
        })}
      </ul>
    </div>
  );
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { Link } from "react-router";

import type { RecurringExpense } from "../../api/types";
import styles from "./PausedAndCancelledSection.module.css";

interface PausedAndCancelledSectionProps {
  expenses: RecurringExpense[];
}

// Spec 12.2: "sección plegable al final del Resumen, 'Pausados y dados de baja (n)', con
// enlace a su detalle" — a native <details> needs no JS state to start collapsed.
export default function PausedAndCancelledSection({ expenses }: PausedAndCancelledSectionProps) {
  if (expenses.length === 0) return null;

  return (
    <details className={styles.wrapper}>
      <summary className={styles.summary}>Pausados y dados de baja ({expenses.length})</summary>
      <ul className={styles.list}>
        {expenses.map((expense) => (
          <li key={expense.id}>
            <Link to={`/expenses/${expense.id}`} className={styles.link}>
              {expense.name}
            </Link>
          </li>
        ))}
      </ul>
    </details>
  );
}

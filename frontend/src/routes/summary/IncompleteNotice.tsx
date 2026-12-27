// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { Link } from "react-router";

import type { RecurringExpense } from "../../api/types";
import styles from "./IncompleteNotice.module.css";

interface IncompleteNoticeProps {
  expenses: RecurringExpense[];
}

// Spec 12.2: "aviso en el Resumen, 'Tienes 2 gastos sin completar', con enlace para
// completarlos" — isIncomplete/missingFields get their first real UI treatment here; until now
// Summary.tsx only used isIncomplete to exclude these from Wallet, with nowhere to finish them.
export default function IncompleteNotice({ expenses }: IncompleteNoticeProps) {
  if (expenses.length === 0) return null;

  return (
    <div className={styles.banner}>
      <p className={styles.text}>
        Tienes {expenses.length} {expenses.length === 1 ? "gasto sin completar" : "gastos sin completar"}:
      </p>
      <ul className={styles.list}>
        {expenses.map((expense) => (
          <li key={expense.id}>
            <Link to={`/expenses/${expense.id}/edit`} className={styles.link}>
              {expense.name}
            </Link>
          </li>
        ))}
      </ul>
    </div>
  );
}

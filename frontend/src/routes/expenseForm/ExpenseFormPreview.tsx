// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";

import type { RecurringExpense } from "../../api/types";
import styles from "./ExpenseFormPreview.module.css";
import SubscriptionCard from "../summary/SubscriptionCard";

interface ExpenseFormPreviewProps {
  expense: RecurringExpense | null;
}

// Spec 12.1 item 7: "Vista previa 'Así se verá' con POST /api/expenses/preview". The preview
// endpoint returns the exact same calculated shape GET /api/expenses does (accentColor/icon
// defaults included), so the same wallet card from B3 can render it directly — no separate
// "preview card" component duplicating that logic.
export default function ExpenseFormPreview({ expense }: ExpenseFormPreviewProps) {
  const [flipped, setFlipped] = useState(false);

  return (
    <div className={styles.wrapper}>
      <p className={`${styles.title} label`}>Así se verá</p>
      {expense ? (
        <div className={styles.cardBox}>
          <SubscriptionCard expense={expense} flipped={flipped} staggerDelay={0} onToggleFlip={() => setFlipped((f) => !f)} />
        </div>
      ) : (
        <p className={styles.placeholder}>Rellena el nombre y el importe para ver la tarjeta.</p>
      )}
    </div>
  );
}

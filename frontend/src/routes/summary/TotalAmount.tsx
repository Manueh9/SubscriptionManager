// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import AnimatedAmount from "../../components/AnimatedAmount";
import type { Period } from "../../components/PeriodToggle";
import styles from "./TotalAmount.module.css";

interface TotalAmountProps {
  amount: number;
  period: Period;
}

// Dashboard.es.md § 4.3.
export default function TotalAmount({ amount, period }: TotalAmountProps) {
  return (
    <div className={styles.total}>
      <p className="label">Gasto total</p>
      <p className={styles.figure}>
        <AnimatedAmount value={amount} />
        <span className={styles.currency}>€</span>
      </p>
      <p className={styles.period}>{period === "month" ? "al mes" : "al año"}</p>
    </div>
  );
}

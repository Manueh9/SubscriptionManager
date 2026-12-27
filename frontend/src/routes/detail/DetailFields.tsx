// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { RecurringExpenseDetail } from "../../api/types";
import { formatCurrency, formatShortDate } from "../../lib/format";
import styles from "./DetailFields.module.css";

interface DetailFieldsProps {
  expense: RecurringExpenseDetail;
}

// The "datos del gasto" spec 12.1 item 5 asks for, beyond what the card already shows —
// everything here is optional per field (null just means "not set"), so only the fields this
// particular expense actually has get a row.
export default function DetailFields({ expense }: DetailFieldsProps) {
  const fields: { label: string; value: string }[] = [];

  if (expense.description) {
    fields.push({ label: "Descripción", value: expense.description });
  }
  if (expense.startDate) {
    fields.push({ label: "Fecha de inicio", value: formatShortDate(expense.startDate) });
  }
  if (expense.endDate) {
    fields.push({ label: "Fecha de baja", value: formatShortDate(expense.endDate) });
  }
  if (expense.trialEndDate) {
    fields.push({
      label: expense.inTrial ? "En prueba hasta" : "Prueba gratuita hasta",
      value: formatShortDate(expense.trialEndDate),
    });
  }
  if (expense.promoEndDate) {
    fields.push({
      label: "Promoción hasta",
      value:
        expense.priceAfterPromo != null
          ? `${formatShortDate(expense.promoEndDate)} · después ${formatCurrency(expense.priceAfterPromo)}`
          : formatShortDate(expense.promoEndDate),
    });
  }
  if (expense.commitmentEndDate) {
    fields.push({
      label: "Permanencia hasta",
      value:
        expense.earlyCancellationFee != null && expense.earlyCancellationFee > 0
          ? `${formatShortDate(expense.commitmentEndDate)} · penalización ${formatCurrency(expense.earlyCancellationFee)}`
          : formatShortDate(expense.commitmentEndDate),
    });
  }

  if (fields.length === 0) return null;

  return (
    <dl className={styles.grid}>
      {fields.map((field) => (
        <div key={field.label} className={styles.field}>
          <p className={styles.label}>{field.label}</p>
          <p className={styles.value}>{field.value}</p>
        </div>
      ))}
    </dl>
  );
}

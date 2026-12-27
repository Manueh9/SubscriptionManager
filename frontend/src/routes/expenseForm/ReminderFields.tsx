// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import styles from "./FormFields.module.css";

interface ReminderFieldsProps {
  reminderDaysBefore: number;
  /** Only meaningful (and only shown) in edit mode — see the component doc below. */
  remindBeforeCharge: boolean | null;
  remindBeforeDeadline: boolean;
  onRemindBeforeChargeChange: (value: boolean) => void;
  onRemindBeforeDeadlineChange: (value: boolean) => void;
}

// Spec 12.1 item 7: "Avisos: casillas 'N días antes de cada cobro' y 'N días antes de la fecha
// límite de baja'." N is the account-wide AppSettings.ReminderDaysBefore (spec 4.7) — the same
// for every expense, so it's interpolated into the label, not a field this form edits.
//
// RemindBeforeCharge only appears when `remindBeforeCharge` isn't null — i.e. in edit mode.
// RecurringExpenseCreateRequest.cs has no field for it at all: spec 4.3 says it's "fixed at
// creation" (computed from chargesPerYear ≤ 6) and only changeable afterward, by editing — so
// showing an editable checkbox on the create form would control nothing real.
export default function ReminderFields({
  reminderDaysBefore,
  remindBeforeCharge,
  remindBeforeDeadline,
  onRemindBeforeChargeChange,
  onRemindBeforeDeadlineChange,
}: ReminderFieldsProps) {
  return (
    <div className={styles.section}>
      <p className={`${styles.label} label`}>Avisos</p>
      {remindBeforeCharge != null ? (
        <label className={styles.checkboxRow}>
          <input
            type="checkbox"
            checked={remindBeforeCharge}
            onChange={(event) => onRemindBeforeChargeChange(event.target.checked)}
          />
          {reminderDaysBefore} días antes de cada cobro
        </label>
      ) : (
        <p className={styles.hint}>
          El aviso antes de cada cobro se decide solo al guardar (según la frecuencia) — podrás cambiarlo editando.
        </p>
      )}
      <label className={styles.checkboxRow}>
        <input
          type="checkbox"
          checked={remindBeforeDeadline}
          onChange={(event) => onRemindBeforeDeadlineChange(event.target.checked)}
        />
        {reminderDaysBefore} días antes de la fecha límite de baja
      </label>
    </div>
  );
}

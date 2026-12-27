// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { IntervalUnit } from "../../api/types";
import { ALL_INTERVAL_UNITS, INTERVAL_UNIT_LABELS } from "../../lib/intervalUnit";
import styles from "./FormFields.module.css";
import ActiveMonthsGrid from "./ActiveMonthsGrid";

interface FrequencyFieldsProps {
  intervalCount: string;
  intervalUnit: IntervalUnit;
  anchorDate: string;
  useActiveMonths: boolean;
  activeMonths: number;
  onIntervalCountChange: (value: string) => void;
  onIntervalUnitChange: (value: IntervalUnit) => void;
  onAnchorDateChange: (value: string) => void;
  onUseActiveMonthsChange: (value: boolean) => void;
  onActiveMonthsChange: (mask: number) => void;
}

// Spec 12.1 item 7: "Frecuencia 'Cada N + unidad', fecha del próximo cobro y 'Solo en algunos
// meses'". Spec 4.3: ActiveMonths only applies with Day/Week/Month — Year disables the toggle.
export default function FrequencyFields({
  intervalCount,
  intervalUnit,
  anchorDate,
  useActiveMonths,
  activeMonths,
  onIntervalCountChange,
  onIntervalUnitChange,
  onAnchorDateChange,
  onUseActiveMonthsChange,
  onActiveMonthsChange,
}: FrequencyFieldsProps) {
  const canUseActiveMonths = intervalUnit !== "Year";

  return (
    <div className={styles.section}>
      <p className={`${styles.label} label`}>Frecuencia</p>
      <div className={styles.row}>
        <label className={styles.field} style={{ flex: "0 1 90px" }}>
          <span className={styles.fieldLabel}>Cada</span>
          <input
            className={styles.input}
            type="number"
            min={1}
            max={365}
            value={intervalCount}
            onChange={(event) => onIntervalCountChange(event.target.value)}
          />
        </label>
        <label className={styles.field}>
          <span className={styles.fieldLabel}>Unidad</span>
          <select
            className={styles.select}
            value={intervalUnit}
            onChange={(event) => onIntervalUnitChange(event.target.value as IntervalUnit)}
          >
            {ALL_INTERVAL_UNITS.map((unit) => (
              <option key={unit} value={unit}>
                {INTERVAL_UNIT_LABELS[unit]}
              </option>
            ))}
          </select>
        </label>
        <label className={styles.field}>
          <span className={styles.fieldLabel}>Próximo cobro</span>
          <input
            className={styles.input}
            type="date"
            value={anchorDate}
            onChange={(event) => onAnchorDateChange(event.target.value)}
          />
        </label>
      </div>
      <label className={styles.checkboxRow}>
        <input
          type="checkbox"
          checked={useActiveMonths && canUseActiveMonths}
          disabled={!canUseActiveMonths}
          onChange={(event) => onUseActiveMonthsChange(event.target.checked)}
        />
        Solo en algunos meses
      </label>
      {!canUseActiveMonths && <p className={styles.hint}>Solo disponible con una unidad de días, semanas o meses.</p>}
      {useActiveMonths && canUseActiveMonths && (
        <ActiveMonthsGrid value={activeMonths} onChange={onActiveMonthsChange} />
      )}
    </div>
  );
}

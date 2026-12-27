// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import styles from "./ActiveMonthsGrid.module.css";

const MONTH_LABELS = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

interface ActiveMonthsGridProps {
  value: number;
  onChange: (mask: number) => void;
}

// Spec 4.3: ActiveMonths is a 12-bit mask, bit 0 = January.
export default function ActiveMonthsGrid({ value, onChange }: ActiveMonthsGridProps) {
  function toggle(index: number) {
    onChange(value ^ (1 << index));
  }

  return (
    <div className={styles.grid} role="group" aria-label="Meses activos">
      {MONTH_LABELS.map((label, index) => (
        <button
          key={label}
          type="button"
          aria-pressed={(value & (1 << index)) !== 0}
          className={(value & (1 << index)) !== 0 ? styles.monthActive : styles.month}
          onClick={() => toggle(index)}
        >
          {label}
        </button>
      ))}
    </div>
  );
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { ExpenseKind } from "../../api/types";
import { ALL_EXPENSE_KINDS, kindLabel } from "../../lib/kind";
import styles from "./KindChips.module.css";

interface KindChipsProps {
  value: ExpenseKind;
  onChange: (kind: ExpenseKind) => void;
}

// Spec 12.1 item 7's "chips de tipo".
export default function KindChips({ value, onChange }: KindChipsProps) {
  return (
    <div className={styles.chips} role="radiogroup" aria-label="Tipo de gasto">
      {ALL_EXPENSE_KINDS.map((kind) => (
        <button
          key={kind}
          type="button"
          role="radio"
          aria-checked={value === kind}
          className={value === kind ? styles.chipActive : styles.chip}
          onClick={() => onChange(kind)}
        >
          {kindLabel(kind)}
        </button>
      ))}
    </div>
  );
}

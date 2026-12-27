// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { Detection, ExpenseKind } from "../../api/types";
import { cycleLabel } from "../../lib/cycle";
import { ALL_EXPENSE_KINDS, kindLabel } from "../../lib/kind";
import styles from "./DetectionsSection.module.css";

export type DetectionEdit = Partial<Pick<Detection, "name" | "kind" | "amount">>;

interface DetectionRowProps {
  detection: Detection;
  checked: boolean;
  edit: DetectionEdit;
  onCheckedChange: (checked: boolean) => void;
  onEditChange: (patch: DetectionEdit) => void;
}

// Spec 12.1 item 2: "Lista de cobros detectados con casillas, confianza y patrón." Spec 9.8
// lists name/kind/amount/interval/activeMonths as editable before accepting — this row covers
// name/kind/amount (the common corrections: wrong name, miscategorized, wrong amount); interval
// and active-months stay as the detection proposed them, left for a later pass if it turns out
// to matter in practice.
export default function DetectionRow({ detection, checked, edit, onCheckedChange, onEditChange }: DetectionRowProps) {
  const name = edit.name ?? detection.name;
  const kind = edit.kind ?? detection.kind;
  const amount = edit.amount ?? detection.amount;

  return (
    <div className={styles.row}>
      <input type="checkbox" checked={checked} onChange={(event) => onCheckedChange(event.target.checked)} />
      <input
        className={styles.nameInput}
        type="text"
        value={name}
        onChange={(event) => onEditChange({ name: event.target.value })}
      />
      <select
        className={styles.kindSelect}
        value={kind}
        onChange={(event) => onEditChange({ kind: event.target.value as ExpenseKind })}
      >
        {ALL_EXPENSE_KINDS.map((candidate) => (
          <option key={candidate} value={candidate}>
            {kindLabel(candidate)}
          </option>
        ))}
      </select>
      <input
        className={styles.amountInput}
        type="number"
        min={0}
        step="0.01"
        value={amount}
        onChange={(event) => onEditChange({ amount: Number(event.target.value) })}
      />
      <span className={styles.cycle}>
        {cycleLabel({ intervalUnit: detection.intervalUnit, intervalCount: detection.intervalCount, activeMonths: detection.activeMonthsSuggestion })}
      </span>
      <span className={detection.confidence === "High" ? styles.badgeHigh : styles.badgeMedium}>
        {detection.confidence === "High" ? "Confianza alta" : "Confianza media"}
      </span>
      <div className={styles.meta}>
        <span>patrón: {detection.bankConcept}</span>
        <span>{detection.movements.length} cargo{detection.movements.length === 1 ? "" : "s"} encontrados</span>
      </div>
    </div>
  );
}

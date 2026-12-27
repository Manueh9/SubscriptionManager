// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { AmountMode } from "../../api/types";
import styles from "./FormFields.module.css";

const AMOUNT_MODE_LABELS: Record<AmountMode, string> = {
  Fixed: "Fijo",
  Variable: "Variable",
  Approximate: "Aproximado",
};

const ALL_AMOUNT_MODES: AmountMode[] = ["Fixed", "Variable", "Approximate"];

interface AmountModeFieldsProps {
  mode: AmountMode;
  amount: string;
  amountMin: string;
  amountMax: string;
  onModeChange: (mode: AmountMode) => void;
  onAmountChange: (value: string) => void;
  onAmountMinChange: (value: string) => void;
  onAmountMaxChange: (value: string) => void;
  /** False in edit mode: RecurringExpenseUpdateRequest.cs has no AmountMode/AmountMin/AmountMax
   * field at all — the mode can't change after creation, and an Approximate expense's range
   * can't be edited through this endpoint, so neither gets an editable control there. */
  editable?: boolean;
}

// Spec 12.1 item 7: "Modo de importe Fijo / Variable / Aproximado" — spec 4.3: Fixed/Variable
// use a single Amount (Variable's is just "the initial estimate until real charges exist");
// Approximate uses AmountMin/AmountMax instead, and never Amount.
export default function AmountModeFields({
  mode,
  amount,
  amountMin,
  amountMax,
  onModeChange,
  onAmountChange,
  onAmountMinChange,
  onAmountMaxChange,
  editable = true,
}: AmountModeFieldsProps) {
  return (
    <div className={styles.section}>
      <p className={`${styles.label} label`}>Importe</p>
      <div className={styles.segmented} role="radiogroup" aria-label="Modo de importe">
        {ALL_AMOUNT_MODES.map((candidate) => (
          <button
            key={candidate}
            type="button"
            role="radio"
            aria-checked={mode === candidate}
            disabled={!editable}
            className={mode === candidate ? styles.segmentButtonActive : styles.segmentButton}
            onClick={() => onModeChange(candidate)}
          >
            {AMOUNT_MODE_LABELS[candidate]}
          </button>
        ))}
      </div>
      {!editable && mode === "Approximate" && (
        <p className={styles.hint}>
          Entre {amountMin || "?"} € y {amountMax || "?"} € — este rango no se puede editar aquí todavía.
        </p>
      )}
      {mode === "Approximate" ? (
        editable && (
          <div className={styles.row}>
            <label className={styles.field}>
              <span className={styles.fieldLabel}>Importe mínimo</span>
              <input
                className={styles.input}
                type="number"
                min={0}
                step="0.01"
                value={amountMin}
                onChange={(event) => onAmountMinChange(event.target.value)}
              />
            </label>
            <label className={styles.field}>
              <span className={styles.fieldLabel}>Importe máximo</span>
              <input
                className={styles.input}
                type="number"
                min={0}
                step="0.01"
                value={amountMax}
                onChange={(event) => onAmountMaxChange(event.target.value)}
              />
            </label>
          </div>
        )
      ) : (
        <div className={styles.row}>
          <label className={styles.field}>
            <span className={styles.fieldLabel}>{mode === "Variable" ? "Estimación inicial" : "Importe"}</span>
            <input
              className={styles.input}
              type="number"
              min={0}
              step="0.01"
              value={amount}
              onChange={(event) => onAmountChange(event.target.value)}
            />
          </label>
        </div>
      )}
      {mode === "Variable" && (
        <p className={styles.hint}>Se usará mientras no haya cobros registrados; luego se calcula con la media.</p>
      )}
    </div>
  );
}

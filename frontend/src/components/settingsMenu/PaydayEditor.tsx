// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";

import { ApiError } from "../../api";
import { updateSettings } from "../../api/settings";
import type { AppSettings } from "../../api/types";
import { JUNE_DECEMBER_EXTRA_PAY_MASK } from "../../lib/payday";
import styles from "./SettingsMenu.module.css";

interface PaydayEditorProps {
  settings: AppSettings;
  onSaved: (settings: AppSettings) => void;
  onBack: () => void;
}

// Spec 12.2's "Nómina (día y 12 o 14 pagas)" menu item — unlike Forecast's first-run
// PaydaySetup (shown only while unconfigured, always starting blank), this one is always
// available and prefilled with whatever is already saved, since a payday once set is a normal
// setting to revisit, not a one-time prompt.
export default function PaydayEditor({ settings, onSaved, onBack }: PaydayEditorProps) {
  const [day, setDay] = useState(settings.paydayDay != null ? String(settings.paydayDay) : "");
  const [paymentsPerYear, setPaymentsPerYear] = useState<12 | 14>(settings.paymentsPerYear);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSave() {
    setError(null);
    setSaving(true);
    try {
      const updated = await updateSettings({
        paydayDay: day.trim() === "" ? null : Number(day),
        paymentsPerYear,
        extraPayMonths:
          paymentsPerYear === 14 && settings.paymentsPerYear !== 14 ? JUNE_DECEMBER_EXTRA_PAY_MASK : settings.extraPayMonths,
        reminderDaysBefore: settings.reminderDaysBefore,
        reminderHour: settings.reminderHour,
      });
      onSaved(updated);
    } catch (submitError) {
      setError(
        submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo guardar.") : "No se pudo guardar.",
      );
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className={styles.section}>
      <button type="button" className={styles.backLink} onClick={onBack}>
        ← Atrás
      </button>
      <div className={styles.row}>
        <label className={styles.field}>
          <span className={styles.fieldLabel}>Día del mes</span>
          <input className={styles.input} type="number" min={1} max={31} value={day} onChange={(event) => setDay(event.target.value)} />
        </label>
        <div className={styles.segmented} role="radiogroup" aria-label="Pagas al año">
          <button
            type="button"
            className={paymentsPerYear === 12 ? styles.segmentButtonActive : styles.segmentButton}
            onClick={() => setPaymentsPerYear(12)}
          >
            12
          </button>
          <button
            type="button"
            className={paymentsPerYear === 14 ? styles.segmentButtonActive : styles.segmentButton}
            onClick={() => setPaymentsPerYear(14)}
          >
            14
          </button>
        </div>
        <button type="button" className={styles.saveButton} disabled={saving} onClick={handleSave}>
          {saving ? "Guardando…" : "Guardar"}
        </button>
      </div>
      {error && <p className={styles.error}>{error}</p>}
    </div>
  );
}

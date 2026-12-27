// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";
import type { FormEvent } from "react";

import { ApiError } from "../../api";
import { updateSettings } from "../../api/settings";
import type { AppSettings } from "../../api/types";
import { JUNE_DECEMBER_EXTRA_PAY_MASK } from "../../lib/payday";
import panelStyles from "./ForecastPanels.module.css";
import styles from "./PaydaySetup.module.css";

interface PaydaySetupProps {
  settings: AppSettings;
  onSaved: (settings: AppSettings) => void;
}

// Spec 12.2: "Nómina sin configurar: en Previsión, en lugar del bloque de nómina, '¿Qué día
// cobras la nómina?' con el día y 12 o 14 pagas." Technically part of the undesigned minimum
// (mini-fase I), but built here because Previsión is unusable without it for anyone who
// hasn't set a payday yet — not a scope expansion, the screen's own empty state.
export default function PaydaySetup({ settings, onSaved }: PaydaySetupProps) {
  const [day, setDay] = useState("");
  const [paymentsPerYear, setPaymentsPerYear] = useState<12 | 14>(12);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    const parsedDay = Number(day);
    if (!parsedDay || parsedDay < 1 || parsedDay > 31) {
      setError("Indica un día entre 1 y 31.");
      return;
    }
    setError(null);
    setSaving(true);
    try {
      const updated = await updateSettings({
        paydayDay: parsedDay,
        paymentsPerYear,
        extraPayMonths: paymentsPerYear === 14 ? JUNE_DECEMBER_EXTRA_PAY_MASK : settings.extraPayMonths,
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
    <form className={panelStyles.panel} onSubmit={handleSubmit}>
      <p className="label">¿Qué día cobras la nómina?</p>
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
            12 pagas
          </button>
          <button
            type="button"
            className={paymentsPerYear === 14 ? styles.segmentButtonActive : styles.segmentButton}
            onClick={() => setPaymentsPerYear(14)}
          >
            14 pagas
          </button>
        </div>
        <button type="submit" className={styles.submitButton} disabled={saving}>
          Guardar
        </button>
      </div>
      {error && <p className={styles.error}>{error}</p>}
    </form>
  );
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";
import type { ChangeEvent } from "react";

import { ApiError } from "../api";
import { restoreBackup } from "../api/backup";
import styles from "./DataToolPanels.module.css";

interface BackupRestorePanelProps {
  onRestored: () => void;
}

// Spec 11.1: "la interfaz debe pedir confirmación antes de llamar a este endpoint: 'Se
// sustituirán todos tus datos actuales'" — this is that confirmation, word for word.
export default function BackupRestorePanel({ onRestored }: BackupRestorePanelProps) {
  const [file, setFile] = useState<File | null>(null);
  const [restoring, setRestoring] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function handleFileChange(event: ChangeEvent<HTMLInputElement>) {
    const chosen = event.target.files?.[0];
    if (chosen) setFile(chosen);
  }

  async function handleConfirm() {
    if (!file) return;
    setError(null);
    setRestoring(true);
    try {
      await restoreBackup(file);
      onRestored();
    } catch (submitError) {
      setError(
        submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo restaurar la copia.") : "No se pudo restaurar la copia.",
      );
    } finally {
      setRestoring(false);
    }
  }

  if (!file) {
    return (
      <div className={styles.panel}>
        <p className={styles.hint}>Sube el fichero .json de una copia de seguridad exportada desde esta app.</p>
        <label className={styles.fileLabel}>
          Elegir fichero
          <input type="file" accept=".json" onChange={handleFileChange} />
        </label>
        {error && <p className={styles.error}>{error}</p>}
      </div>
    );
  }

  return (
    <div className={styles.panel}>
      <p className={styles.hint}>Se sustituirán todos tus datos actuales por los de esta copia.</p>
      <div className={styles.confirmRow}>
        <button type="button" className={styles.confirmButton} disabled={restoring} onClick={handleConfirm}>
          {restoring ? "Restaurando…" : "Sí, restaurar"}
        </button>
        <button type="button" className={styles.cancelButton} disabled={restoring} onClick={() => setFile(null)}>
          Cancelar
        </button>
      </div>
      {error && <p className={styles.error}>{error}</p>}
    </div>
  );
}

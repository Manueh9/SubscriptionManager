// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";
import type { ChangeEvent } from "react";

import { ApiError } from "../../api";
import { createImportSession } from "../../api/imports";
import type { ImportSession } from "../../api/types";
import styles from "./FileStep.module.css";

interface FileStepProps {
  onSessionCreated: (session: ImportSession) => void;
}

// Spec 12.1 item 2, step 1: "Importar el extracto de tu banco". Accepts .csv/.xlsx/.xls — the
// backend sniffs the real format from content, not the extension (Import/SpreadsheetReader.cs),
// so the `accept` attribute here is only a UI hint, never relied on for validation.
export default function FileStep({ onSessionCreated }: FileStepProps) {
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleFileChange(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    if (!file) return;
    setError(null);
    setLoading(true);
    try {
      const session = await createImportSession(file);
      onSessionCreated(session);
    } catch (submitError) {
      setError(
        submitError instanceof ApiError
          ? (submitError.detail ?? submitError.title ?? "No se pudo subir el fichero.")
          : "No se pudo subir el fichero.",
      );
    } finally {
      setLoading(false);
      event.target.value = "";
    }
  }

  return (
    <div className={styles.dropzone}>
      <p className="label">Importar extracto bancario</p>
      <p className={styles.hint}>Sube el fichero .csv, .xlsx o .xls de tu banco — hasta 10 MB.</p>
      <label className={styles.fileLabel}>
        {loading ? "Subiendo…" : "Elegir fichero"}
        <input type="file" accept=".csv,.xlsx,.xls" disabled={loading} onChange={handleFileChange} />
      </label>
      {error && <p className={styles.error}>{error}</p>}
    </div>
  );
}

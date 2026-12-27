// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";
import type { ChangeEvent } from "react";

import { ApiError } from "../api";
import { commitWallos, previewWallos } from "../api/wallos";
import type { WallosCandidate } from "../api/types";
import { formatCurrency } from "../lib/format";
import { kindLabel } from "../lib/kind";
import styles from "./DataToolPanels.module.css";

interface WallosImportPanelProps {
  onImported: () => void;
}

// Spec 11.2: no session, unlike the bank-import flow (F) — preview returns the whole mapped
// list at once, and commit takes it straight back (edited or not), with no id to look
// anything up by.
export default function WallosImportPanel({ onImported }: WallosImportPanelProps) {
  const [candidates, setCandidates] = useState<WallosCandidate[] | null>(null);
  const [selected, setSelected] = useState<Set<number>>(new Set());
  const [loading, setLoading] = useState(false);
  const [committing, setCommitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleFileChange(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    if (!file) return;
    setError(null);
    setLoading(true);
    try {
      const result = await previewWallos(file);
      setCandidates(result.candidates);
      setSelected(new Set(result.candidates.map((_, index) => index)));
    } catch (submitError) {
      setError(submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo leer el fichero.") : "No se pudo leer el fichero.");
    } finally {
      setLoading(false);
      event.target.value = "";
    }
  }

  function toggle(index: number) {
    setSelected((previous) => {
      const next = new Set(previous);
      if (next.has(index)) {
        next.delete(index);
      } else {
        next.add(index);
      }
      return next;
    });
  }

  async function handleCommit() {
    if (!candidates) return;
    setCommitting(true);
    setError(null);
    try {
      const chosen = candidates.filter((_, index) => selected.has(index)).map(({ warnings: _warnings, ...rest }) => rest);
      await commitWallos({ candidates: chosen });
      onImported();
    } catch (submitError) {
      setError(
        submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo importar.") : "No se pudo importar.",
      );
    } finally {
      setCommitting(false);
    }
  }

  if (!candidates) {
    return (
      <div className={styles.panel}>
        <p className={styles.hint}>Sube el fichero JSON exportado por Wallos.</p>
        <label className={styles.fileLabel}>
          {loading ? "Analizando…" : "Elegir fichero"}
          <input type="file" accept=".json" disabled={loading} onChange={handleFileChange} />
        </label>
        {error && <p className={styles.error}>{error}</p>}
      </div>
    );
  }

  return (
    <div className={styles.panel}>
      <ul className={styles.candidateList}>
        {candidates.map((candidate, index) => (
          <li key={index} className={styles.candidateRow}>
            <input type="checkbox" checked={selected.has(index)} onChange={() => toggle(index)} />
            <div className={styles.candidateMain}>
              <span className={styles.candidateName}>{candidate.name}</span>
              <span className={styles.candidateMeta}>
                {kindLabel(candidate.kind)} · {formatCurrency(candidate.amount)}
              </span>
              {candidate.warnings.map((warning) => (
                <span key={warning} className={styles.candidateWarning}>
                  {warning}
                </span>
              ))}
            </div>
          </li>
        ))}
      </ul>
      <button type="button" className={styles.commitButton} disabled={committing || selected.size === 0} onClick={handleCommit}>
        {committing ? "Importando…" : `Importar ${selected.size} seleccionado${selected.size === 1 ? "" : "s"}`}
      </button>
      {error && <p className={styles.error}>{error}</p>}
    </div>
  );
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";
import type { ChangeEvent } from "react";

import { ApiError } from "../../api";
import { addImportFile } from "../../api/imports";
import type { CommitImportResult, ImportFile, ImportSession } from "../../api/types";
import styles from "./ReviewStep.module.css";
import ColumnMappingTable from "./ColumnMappingTable";
import DetectionsSection from "./DetectionsSection";

interface ReviewStepProps {
  session: ImportSession;
  onSessionUpdated: (session: ImportSession) => void;
  onCommitted: (result: CommitImportResult) => void;
}

// Spec 12.1 item 2, step 2 — one ColumnMappingTable per file in the session (apartado 9.9: a
// session can hold more than one file, "otro banco u otro periodo"), plus a way to add more
// before moving on, and (mini-fase F2) the detected-charges review below them.
export default function ReviewStep({ session, onSessionUpdated, onCommitted }: ReviewStepProps) {
  const [addingFile, setAddingFile] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function handleFileUpdated(updatedFile: ImportFile) {
    onSessionUpdated({
      ...session,
      files: session.files.map((file) => (file.fileId === updatedFile.fileId ? updatedFile : file)),
    });
  }

  async function handleAddFile(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    if (!file) return;
    setError(null);
    setAddingFile(true);
    try {
      const updatedSession = await addImportFile(session.importId, file);
      onSessionUpdated(updatedSession);
    } catch (submitError) {
      setError(
        submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo añadir el fichero.") : "No se pudo añadir el fichero.",
      );
    } finally {
      setAddingFile(false);
      event.target.value = "";
    }
  }

  return (
    <div className={styles.wrapper}>
      {session.files.map((file) => (
        <ColumnMappingTable key={file.fileId} importId={session.importId} file={file} onFileUpdated={handleFileUpdated} />
      ))}
      <label className={styles.addFile}>
        {addingFile ? "Subiendo…" : "+ Añadir otro fichero"}
        <input type="file" accept=".csv,.xlsx,.xls" disabled={addingFile} onChange={handleAddFile} />
      </label>
      {error && <p className={styles.note}>{error}</p>}
      <DetectionsSection importId={session.importId} onCommitted={onCommitted} />
    </div>
  );
}

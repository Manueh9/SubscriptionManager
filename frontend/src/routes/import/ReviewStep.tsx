import { useState } from "react";
import type { ChangeEvent } from "react";

import { ApiError } from "../../api";
import { addImportFile } from "../../api/imports";
import type { ImportFile, ImportSession } from "../../api/types";
import styles from "./ReviewStep.module.css";
import ColumnMappingTable from "./ColumnMappingTable";

interface ReviewStepProps {
  session: ImportSession;
  onSessionUpdated: (session: ImportSession) => void;
}

// Spec 12.1 item 2, step 2 — one ColumnMappingTable per file in the session (apartado 9.9: a
// session can hold more than one file, "otro banco u otro periodo"), plus a way to add more
// before moving on. Mini-fase F2 adds the detections list and the button that actually moves
// past this step.
export default function ReviewStep({ session, onSessionUpdated }: ReviewStepProps) {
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
      <p className={styles.note}>Revisa que las columnas estén bien asignadas — la lista de cobros detectados llega en la mini-fase F2.</p>
    </div>
  );
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";

import { ApiError } from "../../api";
import { updateImportMapping } from "../../api/imports";
import type { ColumnMapping, ImportFile } from "../../api/types";
import { formatCurrency, formatShortDate } from "../../lib/format";
import styles from "./ColumnMappingTable.module.css";

interface ColumnMappingTableProps {
  importId: string;
  file: ImportFile;
  onFileUpdated: (file: ImportFile) => void;
}

interface ColumnSelectProps {
  label: string;
  value: number | null;
  columns: string[];
  onChange: (value: number | null) => void;
}

function ColumnSelect({ label, value, columns, onChange }: ColumnSelectProps) {
  return (
    <label className={styles.field}>
      <span className={styles.fieldLabel}>{label}</span>
      <select
        className={styles.select}
        value={value ?? ""}
        onChange={(event) => onChange(event.target.value === "" ? null : Number(event.target.value))}
      >
        <option value="">(ninguna)</option>
        {columns.map((column, index) => (
          <option key={index} value={index}>
            {column || `Columna ${index + 1}`}
          </option>
        ))}
      </select>
    </label>
  );
}

// Spec 12.1 item 2: "Este paso no está dibujado en el prototipo: hazlo sencillo, con una tabla
// de 5 filas y un desplegable por dato." One dropdown per mapped data point (date, concept,
// amount — or debit/credit instead of amount), not one per raw spreadsheet column; `columns`
// (the file's real headers) is what fills each dropdown's options. The 5-row preview below
// uses `sampleRows` as the backend already re-interprets them with whatever mapping is
// current — Import/FileAnalysis.cs caps that at exactly 5 rows, so there's nothing to slice
// here.
export default function ColumnMappingTable({ importId, file, onFileUpdated }: ColumnMappingTableProps) {
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // ColumnMapping.cs: either AmountColumn is set, or DebitColumn+CreditColumn are — never both.
  const mode: "amount" | "debitCredit" = file.mapping.debitColumn != null || file.mapping.creditColumn != null ? "debitCredit" : "amount";

  async function applyMapping(mapping: ColumnMapping) {
    setSaving(true);
    setError(null);
    try {
      const updated = await updateImportMapping(importId, file.fileId, { mapping });
      onFileUpdated(updated);
    } catch (submitError) {
      setError(
        submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo actualizar.") : "No se pudo actualizar.",
      );
    } finally {
      setSaving(false);
    }
  }

  async function handleSheetChange(sheetName: string) {
    setSaving(true);
    setError(null);
    try {
      const updated = await updateImportMapping(importId, file.fileId, { sheetName });
      onFileUpdated(updated);
    } catch (submitError) {
      setError(
        submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo cambiar de hoja.") : "No se pudo cambiar de hoja.",
      );
    } finally {
      setSaving(false);
    }
  }

  function setMode(newMode: "amount" | "debitCredit") {
    if (newMode === mode) return;
    applyMapping(
      newMode === "amount"
        ? { ...file.mapping, amountColumn: 0, debitColumn: null, creditColumn: null }
        : { ...file.mapping, amountColumn: null, signColumn: null, debitColumn: 0, creditColumn: null },
    );
  }

  function updateField(field: keyof ColumnMapping, value: number | null) {
    applyMapping({ ...file.mapping, [field]: value });
  }

  return (
    <div className={styles.card}>
      <div className={styles.header}>
        <p className={styles.fileName}>{file.fileName}</p>
        {file.sheets.length > 1 && (
          <select className={styles.sheetSelect} value={file.sheetName} onChange={(event) => handleSheetChange(event.target.value)}>
            {file.sheets.map((sheet) => (
              <option key={sheet} value={sheet}>
                {sheet}
              </option>
            ))}
          </select>
        )}
        <span className={file.mappingConfidence === "Low" ? styles.badgeLow : styles.badgeHigh}>
          {file.mappingConfidence === "Low" ? "Confianza baja — revisa las columnas" : "Confianza alta"}
        </span>
      </div>

      <div className={styles.fieldsRow}>
        <ColumnSelect label="Fecha" value={file.mapping.dateColumn} columns={file.columns} onChange={(value) => updateField("dateColumn", value)} />
        <ColumnSelect
          label="Concepto"
          value={file.mapping.conceptColumn}
          columns={file.columns}
          onChange={(value) => updateField("conceptColumn", value)}
        />
      </div>

      <div className={styles.segmented} role="radiogroup" aria-label="Cómo viene el importe">
        <button
          type="button"
          role="radio"
          aria-checked={mode === "amount"}
          className={mode === "amount" ? styles.segmentButtonActive : styles.segmentButton}
          onClick={() => setMode("amount")}
        >
          Importe en una columna
        </button>
        <button
          type="button"
          role="radio"
          aria-checked={mode === "debitCredit"}
          className={mode === "debitCredit" ? styles.segmentButtonActive : styles.segmentButton}
          onClick={() => setMode("debitCredit")}
        >
          Cargo y abono por separado
        </button>
      </div>

      {mode === "amount" ? (
        <div className={styles.fieldsRow}>
          <ColumnSelect
            label="Importe"
            value={file.mapping.amountColumn}
            columns={file.columns}
            onChange={(value) => updateField("amountColumn", value)}
          />
          <ColumnSelect
            label="Signo (opcional)"
            value={file.mapping.signColumn}
            columns={file.columns}
            onChange={(value) => updateField("signColumn", value)}
          />
        </div>
      ) : (
        <div className={styles.fieldsRow}>
          <ColumnSelect label="Cargo" value={file.mapping.debitColumn} columns={file.columns} onChange={(value) => updateField("debitColumn", value)} />
          <ColumnSelect label="Abono" value={file.mapping.creditColumn} columns={file.columns} onChange={(value) => updateField("creditColumn", value)} />
        </div>
      )}

      <p className="label">Así se interpretan las primeras filas</p>
      <table className={styles.table}>
        <thead>
          <tr>
            <th>Fecha</th>
            <th>Concepto</th>
            <th>Importe</th>
          </tr>
        </thead>
        <tbody>
          {file.sampleRows.map((row, index) => (
            <tr key={index}>
              <td>{row.date ? formatShortDate(row.date) : "—"}</td>
              <td>{row.concept || "—"}</td>
              <td className="tabular-nums">{row.amount != null ? formatCurrency(row.amount) : "—"}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {file.skippedRows > 0 && (
        <p className={styles.hint}>{file.skippedRows} filas descartadas (vacías, sin fecha o sin importe válido).</p>
      )}
      {saving && <p className={styles.hint}>Actualizando…</p>}
      {error && <p className={styles.error}>{error}</p>}
    </div>
  );
}

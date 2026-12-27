// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";
import { Link } from "react-router";

import { ApiError } from "../../api";
import { expenseToUpdateInput, getExpense, updateExpense } from "../../api/expenses";
import type { CommitImportResult, PriceChangeCandidate } from "../../api/types";
import { formatCurrency } from "../../lib/format";
import styles from "./DoneStep.module.css";

interface DoneStepProps {
  result: CommitImportResult;
}

// Spec 12.1 item 2's "Listo" step. Spec 9.8: price-change candidates are only flagged by
// commit, never applied by it — "la interfaz pregunta... y, si el usuario acepta, hace el PUT
// normal, que crea el registro en PriceHistory". This is that prompt.
export default function DoneStep({ result }: DoneStepProps) {
  const [resolved, setResolved] = useState<Set<number>>(new Set());
  const [updatingId, setUpdatingId] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);

  async function handleAccept(candidate: PriceChangeCandidate) {
    setUpdatingId(candidate.expenseId);
    setError(null);
    try {
      const expense = await getExpense(candidate.expenseId);
      await updateExpense(candidate.expenseId, { ...expenseToUpdateInput(expense), amount: candidate.newAmount });
      setResolved((previous) => new Set(previous).add(candidate.expenseId));
    } catch (submitError) {
      setError(
        submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo actualizar el precio.") : "No se pudo actualizar el precio.",
      );
    } finally {
      setUpdatingId(null);
    }
  }

  const createdCount = result.createdExpenseIds.length;
  const updatedCount = result.updatedExpenseIds.length;

  return (
    <div className={styles.section}>
      <p className="label">Listo</p>
      <p className={styles.summary}>
        {createdCount} gasto{createdCount === 1 ? "" : "s"} nuevo{createdCount === 1 ? "" : "s"}
        {updatedCount > 0 && `, ${updatedCount} actualizado${updatedCount === 1 ? "" : "s"}`}
      </p>

      {result.priceChangeCandidates.length > 0 && (
        <div className={styles.section}>
          <p className="label">Cambios de precio detectados</p>
          {result.priceChangeCandidates.map((candidate) => (
            <div key={candidate.expenseId} className={styles.priceChangeRow}>
              {resolved.has(candidate.expenseId) ? (
                <span className={styles.resolved}>Actualizado a {formatCurrency(candidate.newAmount)}</span>
              ) : (
                <>
                  <span>
                    ¿Actualizar el precio de {formatCurrency(candidate.currentAmount)} a {formatCurrency(candidate.newAmount)}?
                  </span>
                  <button
                    type="button"
                    className={styles.acceptButton}
                    disabled={updatingId === candidate.expenseId}
                    onClick={() => handleAccept(candidate)}
                  >
                    Actualizar
                  </button>
                </>
              )}
            </div>
          ))}
          {error && <p className={styles.error}>{error}</p>}
        </div>
      )}

      <Link to="/snapshot" className={styles.link}>
        Ver tu foto
      </Link>
    </div>
  );
}

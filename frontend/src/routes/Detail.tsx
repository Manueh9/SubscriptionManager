// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";

import { ApiError } from "../api";
import { deleteExpense, getExpense, setExpenseStatus } from "../api/expenses";
import type { RecurringExpenseDetail } from "../api/types";
import Header from "../components/Header";
import styles from "./Detail.module.css";
import DeadlinePanel from "./detail/DeadlinePanel";
import DetailFields from "./detail/DetailFields";
import PriceHistoryPanel from "./detail/PriceHistoryPanel";
import SubscriptionCard from "./summary/SubscriptionCard";

// Spec 12.1 item 5: the card (reused from the wallet, B3) plus its data, the two status
// buttons, and two optional panels (deadline, price history) — no design doc for this screen,
// Dashboard.es.md is Resumen-only, so the layout here follows spec 12.1's bullet list directly.
export default function Detail() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const expenseId = Number(id);
  const [expense, setExpense] = useState<RecurringExpenseDetail | null>(null);
  const [flipped, setFlipped] = useState(false);
  const [confirmingDelete, setConfirmingDelete] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [deleteError, setDeleteError] = useState<string | null>(null);

  // Reset during render (same pattern as Wallet's period reset in B3) when navigating from one
  // expense's detail straight to another's, so the effect below only ever does the one thing
  // it's for — fetching — instead of also resetting state on its own.
  const [loadedId, setLoadedId] = useState(expenseId);
  if (expenseId !== loadedId) {
    setLoadedId(expenseId);
    setExpense(null);
    setConfirmingDelete(false);
    setDeleteError(null);
  }

  useEffect(() => {
    let cancelled = false;
    getExpense(expenseId).then((data) => {
      if (!cancelled) setExpense(data);
    });
    return () => {
      cancelled = true;
    };
  }, [expenseId]);

  async function handleStatusToggle() {
    if (!expense) return;
    await setExpenseStatus(expense.id, expense.status === "Active" ? "Cancelled" : "Active");
    const refreshed = await getExpense(expenseId);
    setExpense(refreshed);
  }

  async function handleDelete() {
    if (!expense) return;
    setDeleteError(null);
    setDeleting(true);
    try {
      await deleteExpense(expense.id);
      navigate("/");
    } catch (error) {
      setDeleteError(error instanceof ApiError ? (error.detail ?? error.title ?? "No se pudo borrar.") : "No se pudo borrar.");
      setDeleting(false);
    }
  }

  if (!expense) {
    return (
      <div className={styles.page}>
        <Header />
        <p className={styles.loading}>Cargando…</p>
      </div>
    );
  }

  const hasPriceHistory = expense.charges.length > 0 || expense.priceHistory.length > 0;
  const hasDeadline = expense.cancellationDeadline != null && expense.noticeAmount != null && expense.noticeUnit != null;

  return (
    <div className={styles.page}>
      <Header />
      <main className={styles.content}>
        <div className={styles.cardColumn}>
          <div className={styles.card}>
            <SubscriptionCard expense={expense} flipped={flipped} staggerDelay={0} onToggleFlip={() => setFlipped((f) => !f)} />
          </div>
          <div className={styles.actions}>
            <Link to={`/expenses/${expense.id}/edit`} className={styles.actionPrimary}>
              Editar
            </Link>
            <button type="button" className={styles.actionSecondary} onClick={handleStatusToggle}>
              {expense.status === "Active" ? "Marcar como dado de baja" : "Reactivar"}
            </button>
            {!confirmingDelete && (
              <button type="button" className={styles.actionDanger} onClick={() => setConfirmingDelete(true)}>
                Borrar
              </button>
            )}
          </div>
          {confirmingDelete && (
            <div className={styles.deleteSection}>
              <p className={styles.deleteHint}>
                Se borrará este gasto junto con sus cobros y su historial de precio. Esto no se puede deshacer.
              </p>
              <div className={styles.deleteConfirmRow}>
                <button type="button" className={styles.deleteConfirmButton} disabled={deleting} onClick={handleDelete}>
                  {deleting ? "Borrando…" : "Sí, borrar"}
                </button>
                <button
                  type="button"
                  className={styles.cancelButton}
                  disabled={deleting}
                  onClick={() => setConfirmingDelete(false)}
                >
                  Cancelar
                </button>
              </div>
              {deleteError && <p className={styles.deleteError}>{deleteError}</p>}
            </div>
          )}
        </div>
        <div className={styles.detailsColumn}>
          <DetailFields expense={expense} />
          {hasDeadline && (
            <DeadlinePanel
              expenseId={expense.id}
              deadline={expense.cancellationDeadline!}
              noticeAmount={expense.noticeAmount!}
              noticeUnit={expense.noticeUnit!}
            />
          )}
          {hasPriceHistory && (
            <PriceHistoryPanel
              priceChange={expense.priceChange}
              totalPaid={expense.totalPaid}
              series={expense.priceHistorySeries}
              accentColor={expense.accentColor}
            />
          )}
        </div>
      </main>
    </div>
  );
}

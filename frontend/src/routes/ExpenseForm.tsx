// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import { useNavigate, useParams } from "react-router";

import { ApiError } from "../api";
import { createExpense, deleteExpense, getExpense, previewExpense, updateExpense } from "../api/expenses";
import type { ExpenseInput, ExpenseUpdateInput } from "../api/expenses";
import { getSettings } from "../api/settings";
import type {
  AmountMode,
  CatalogItem,
  ExpenseKind,
  IntervalUnit,
  NoticeUnit,
  RecurringExpense,
  RecurringExpenseDetail,
} from "../api/types";
import Header from "../components/Header";
import styles from "./ExpenseForm.module.css";
import AmountModeFields from "./expenseForm/AmountModeFields";
import CatalogSearch from "./expenseForm/CatalogSearch";
import ContractFields from "./expenseForm/ContractFields";
import ExpenseFormPreview from "./expenseForm/ExpenseFormPreview";
import FrequencyFields from "./expenseForm/FrequencyFields";
import KindChips from "./expenseForm/KindChips";
import ReminderFields from "./expenseForm/ReminderFields";

interface FormState {
  name: string;
  kind: ExpenseKind;
  amountMode: AmountMode;
  amount: string;
  amountMin: string;
  amountMax: string;
  intervalCount: string;
  intervalUnit: IntervalUnit;
  anchorDate: string;
  useActiveMonths: boolean;
  activeMonths: number;
  catalogId: string | null;
  commitmentEnabled: boolean;
  commitmentEndDate: string;
  earlyCancellationFee: string;
  promoEnabled: boolean;
  promoEndDate: string;
  priceAfterPromo: string;
  trialEnabled: boolean;
  trialEndDate: string;
  noticeEnabled: boolean;
  noticeAmount: string;
  noticeUnit: NoticeUnit;
  remindBeforeDeadline: boolean;
}

const INITIAL_STATE: FormState = {
  name: "",
  kind: "Subscription",
  amountMode: "Fixed",
  amount: "",
  amountMin: "",
  amountMax: "",
  intervalCount: "1",
  intervalUnit: "Month",
  anchorDate: "",
  useActiveMonths: false,
  activeMonths: 0,
  catalogId: null,
  // Spec 12.1 item 7: "todos apagados por defecto".
  commitmentEnabled: false,
  commitmentEndDate: "",
  earlyCancellationFee: "",
  promoEnabled: false,
  promoEndDate: "",
  priceAfterPromo: "",
  trialEnabled: false,
  trialEndDate: "",
  noticeEnabled: false,
  noticeAmount: "",
  noticeUnit: "Month",
  // Spec 4.3 default.
  remindBeforeDeadline: true,
};

function parseNumber(value: string): number | undefined {
  if (value.trim() === "") return undefined;
  const parsed = Number(value);
  return Number.isNaN(parsed) ? undefined : parsed;
}

function buildCreateInput(state: FormState): ExpenseInput {
  const input: ExpenseInput = {
    name: state.name || undefined,
    kind: state.kind,
    amountMode: state.amountMode,
    intervalCount: parseNumber(state.intervalCount) ?? 1,
    intervalUnit: state.intervalUnit,
    anchorDate: state.anchorDate || undefined,
    catalogId: state.catalogId ?? undefined,
    activeMonths: state.useActiveMonths && state.intervalUnit !== "Year" ? state.activeMonths : undefined,
    commitmentEndDate: state.commitmentEnabled ? state.commitmentEndDate || undefined : undefined,
    earlyCancellationFee: state.commitmentEnabled ? parseNumber(state.earlyCancellationFee) : undefined,
    promoEndDate: state.promoEnabled ? state.promoEndDate || undefined : undefined,
    priceAfterPromo: state.promoEnabled ? parseNumber(state.priceAfterPromo) : undefined,
    trialEndDate: state.trialEnabled ? state.trialEndDate || undefined : undefined,
    noticeAmount: state.noticeEnabled ? parseNumber(state.noticeAmount) : undefined,
    noticeUnit: state.noticeEnabled ? state.noticeUnit : undefined,
    remindBeforeDeadline: state.remindBeforeDeadline,
  };

  if (state.amountMode === "Approximate") {
    input.amountMin = parseNumber(state.amountMin);
    input.amountMax = parseNumber(state.amountMax);
  } else {
    input.amount = parseNumber(state.amount);
  }

  return input;
}

// RecurringExpenseUpdateRequest.cs has no optional field and no AmountMode/AmountMin/AmountMax
// at all (see api/expenses.ts's ExpenseUpdateInput doc) — accentColor/icon/startDate/endDate
// aren't edited by this form, so they're carried over unchanged from the fetched `original`,
// and Amount only actually changes anything for a Fixed/Variable expense (Approximate's own
// range can't be sent here, so its stored value is preserved as-is).
function buildUpdateInput(state: FormState, original: RecurringExpenseDetail, remindBeforeCharge: boolean): ExpenseUpdateInput {
  return {
    name: state.name,
    description: original.description,
    kind: state.kind,
    intervalCount: parseNumber(state.intervalCount) ?? 1,
    intervalUnit: state.intervalUnit,
    anchorDate: state.anchorDate || null,
    activeMonths: state.useActiveMonths && state.intervalUnit !== "Year" ? state.activeMonths : null,
    startDate: original.startDate,
    endDate: original.endDate,
    amount: state.amountMode === "Approximate" ? original.amount : (parseNumber(state.amount) ?? null),
    commitmentEndDate: state.commitmentEnabled ? state.commitmentEndDate || null : null,
    earlyCancellationFee: state.commitmentEnabled ? (parseNumber(state.earlyCancellationFee) ?? null) : null,
    promoEndDate: state.promoEnabled ? state.promoEndDate || null : null,
    priceAfterPromo: state.promoEnabled ? (parseNumber(state.priceAfterPromo) ?? null) : null,
    trialEndDate: state.trialEnabled ? state.trialEndDate || null : null,
    noticeAmount: state.noticeEnabled ? (parseNumber(state.noticeAmount) ?? null) : null,
    noticeUnit: state.noticeEnabled ? state.noticeUnit : null,
    remindBeforeCharge,
    remindBeforeDeadline: state.remindBeforeDeadline,
    accentColor: original.accentColor,
    icon: original.icon,
    catalogId: state.catalogId,
  };
}

function expenseToFormState(expense: RecurringExpenseDetail): FormState {
  return {
    name: expense.name,
    kind: expense.kind,
    amountMode: expense.amountMode,
    amount: expense.amount != null ? String(expense.amount) : "",
    amountMin: expense.amountMin != null ? String(expense.amountMin) : "",
    amountMax: expense.amountMax != null ? String(expense.amountMax) : "",
    intervalCount: String(expense.intervalCount),
    intervalUnit: expense.intervalUnit,
    anchorDate: expense.anchorDate ?? "",
    useActiveMonths: expense.activeMonths != null,
    activeMonths: expense.activeMonths ?? 0,
    catalogId: expense.catalogId,
    commitmentEnabled: expense.commitmentEndDate != null,
    commitmentEndDate: expense.commitmentEndDate ?? "",
    earlyCancellationFee: expense.earlyCancellationFee != null ? String(expense.earlyCancellationFee) : "",
    promoEnabled: expense.promoEndDate != null,
    promoEndDate: expense.promoEndDate ?? "",
    priceAfterPromo: expense.priceAfterPromo != null ? String(expense.priceAfterPromo) : "",
    trialEnabled: expense.trialEndDate != null,
    trialEndDate: expense.trialEndDate ?? "",
    noticeEnabled: expense.noticeAmount != null,
    noticeAmount: expense.noticeAmount != null ? String(expense.noticeAmount) : "",
    noticeUnit: expense.noticeUnit ?? "Month",
    remindBeforeDeadline: expense.remindBeforeDeadline,
  };
}

// Spec 12.1 item 7, both paths now: create (D1) and edit (D2).
export default function ExpenseForm() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [state, setState] = useState<FormState>(INITIAL_STATE);
  const [original, setOriginal] = useState<RecurringExpenseDetail | null>(null);
  // null until an edited expense's own value loads — ReminderFields reads that as "still on
  // the create path", where this flag has no backend field to control at all (see its doc).
  const [remindBeforeCharge, setRemindBeforeCharge] = useState<boolean | null>(null);
  const [reminderDaysBefore, setReminderDaysBefore] = useState(7);
  const [preview, setPreview] = useState<RecurringExpense | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [confirmingDelete, setConfirmingDelete] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const [deleteError, setDeleteError] = useState<string | null>(null);

  // Same render-time reset as Detail.tsx (mini-fase C): navigating from editing one expense
  // straight to editing another keeps this component mounted, with only `id` changing.
  const [loadedId, setLoadedId] = useState(id);
  if (id !== loadedId) {
    setLoadedId(id);
    setState(INITIAL_STATE);
    setOriginal(null);
    setRemindBeforeCharge(null);
    setConfirmingDelete(false);
    setDeleteError(null);
  }

  useEffect(() => {
    getSettings().then((settings) => setReminderDaysBefore(settings.reminderDaysBefore));
  }, []);

  useEffect(() => {
    if (!id) return;
    let cancelled = false;
    getExpense(Number(id)).then((expense) => {
      if (cancelled) return;
      setOriginal(expense);
      setRemindBeforeCharge(expense.remindBeforeCharge);
      setState(expenseToFormState(expense));
    });
    return () => {
      cancelled = true;
    };
  }, [id]);

  useEffect(() => {
    let cancelled = false;
    const timeout = setTimeout(() => {
      previewExpense(buildCreateInput(state))
        .then((result) => {
          if (!cancelled) setPreview(result);
        })
        .catch(() => {
          // An incomplete/invalid form state (e.g. no name yet) just keeps the last good
          // preview on screen instead of flashing it away on every keystroke.
        });
    }, 350);
    return () => {
      cancelled = true;
      clearTimeout(timeout);
    };
  }, [state]);

  function handleSelectCatalogItem(item: CatalogItem) {
    setState((previous) => ({
      ...previous,
      name: item.name,
      kind: item.kind,
      intervalCount: String(item.intervalCount),
      intervalUnit: item.intervalUnit,
      amountMode: item.amountMode,
      useActiveMonths: item.activeMonths != null,
      activeMonths: item.activeMonths ?? 0,
      catalogId: item.id,
      noticeEnabled: item.notice != null,
      noticeAmount: item.notice ? String(item.notice.amount) : previous.noticeAmount,
      noticeUnit: item.notice?.unit ?? previous.noticeUnit,
    }));
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setSubmitError(null);
    setSubmitting(true);
    try {
      if (id && original) {
        const updated = await updateExpense(Number(id), buildUpdateInput(state, original, remindBeforeCharge ?? false));
        navigate(`/expenses/${updated.id}`);
      } else {
        const created = await createExpense(buildCreateInput(state));
        navigate(`/expenses/${created.id}`);
      }
    } catch (error) {
      setSubmitError(error instanceof ApiError ? (error.detail ?? error.title ?? "No se pudo guardar.") : "No se pudo guardar.");
    } finally {
      setSubmitting(false);
    }
  }

  async function handleDelete() {
    if (!id) return;
    setDeleteError(null);
    setDeleting(true);
    try {
      await deleteExpense(Number(id));
      navigate("/");
    } catch (error) {
      setDeleteError(error instanceof ApiError ? (error.detail ?? error.title ?? "No se pudo borrar.") : "No se pudo borrar.");
      setDeleting(false);
    }
  }

  if (id && !original) {
    return (
      <div className={styles.page}>
        <Header />
        <p className={styles.placeholder}>Cargando…</p>
      </div>
    );
  }

  return (
    <div className={styles.page}>
      <Header />
      <h1 className={styles.title}>{id ? "Editar gasto" : "Nuevo gasto"}</h1>
      <form className={styles.content} onSubmit={handleSubmit}>
        <div className={styles.form}>
          <CatalogSearch
            value={state.name}
            onQueryChange={(name) => setState((previous) => ({ ...previous, name, catalogId: null }))}
            onSelect={handleSelectCatalogItem}
          />
          <KindChips value={state.kind} onChange={(kind) => setState((previous) => ({ ...previous, kind }))} />
          <AmountModeFields
            mode={state.amountMode}
            amount={state.amount}
            amountMin={state.amountMin}
            amountMax={state.amountMax}
            editable={!id || state.amountMode !== "Approximate"}
            onModeChange={(amountMode) => setState((previous) => ({ ...previous, amountMode }))}
            onAmountChange={(amount) => setState((previous) => ({ ...previous, amount }))}
            onAmountMinChange={(amountMin) => setState((previous) => ({ ...previous, amountMin }))}
            onAmountMaxChange={(amountMax) => setState((previous) => ({ ...previous, amountMax }))}
          />
          <FrequencyFields
            intervalCount={state.intervalCount}
            intervalUnit={state.intervalUnit}
            anchorDate={state.anchorDate}
            useActiveMonths={state.useActiveMonths}
            activeMonths={state.activeMonths}
            onIntervalCountChange={(intervalCount) => setState((previous) => ({ ...previous, intervalCount }))}
            onIntervalUnitChange={(intervalUnit) => setState((previous) => ({ ...previous, intervalUnit }))}
            onAnchorDateChange={(anchorDate) => setState((previous) => ({ ...previous, anchorDate }))}
            onUseActiveMonthsChange={(useActiveMonths) => setState((previous) => ({ ...previous, useActiveMonths }))}
            onActiveMonthsChange={(activeMonths) => setState((previous) => ({ ...previous, activeMonths }))}
          />
          <ContractFields
            commitmentEnabled={state.commitmentEnabled}
            commitmentEndDate={state.commitmentEndDate}
            earlyCancellationFee={state.earlyCancellationFee}
            onCommitmentEnabledChange={(commitmentEnabled) => setState((previous) => ({ ...previous, commitmentEnabled }))}
            onCommitmentEndDateChange={(commitmentEndDate) => setState((previous) => ({ ...previous, commitmentEndDate }))}
            onEarlyCancellationFeeChange={(earlyCancellationFee) => setState((previous) => ({ ...previous, earlyCancellationFee }))}
            promoEnabled={state.promoEnabled}
            promoEndDate={state.promoEndDate}
            priceAfterPromo={state.priceAfterPromo}
            onPromoEnabledChange={(promoEnabled) => setState((previous) => ({ ...previous, promoEnabled }))}
            onPromoEndDateChange={(promoEndDate) => setState((previous) => ({ ...previous, promoEndDate }))}
            onPriceAfterPromoChange={(priceAfterPromo) => setState((previous) => ({ ...previous, priceAfterPromo }))}
            trialEnabled={state.trialEnabled}
            trialEndDate={state.trialEndDate}
            onTrialEnabledChange={(trialEnabled) => setState((previous) => ({ ...previous, trialEnabled }))}
            onTrialEndDateChange={(trialEndDate) => setState((previous) => ({ ...previous, trialEndDate }))}
            noticeEnabled={state.noticeEnabled}
            noticeAmount={state.noticeAmount}
            noticeUnit={state.noticeUnit}
            onNoticeEnabledChange={(noticeEnabled) => setState((previous) => ({ ...previous, noticeEnabled }))}
            onNoticeAmountChange={(noticeAmount) => setState((previous) => ({ ...previous, noticeAmount }))}
            onNoticeUnitChange={(noticeUnit) => setState((previous) => ({ ...previous, noticeUnit }))}
          />
          <ReminderFields
            reminderDaysBefore={reminderDaysBefore}
            remindBeforeCharge={id ? remindBeforeCharge : null}
            remindBeforeDeadline={state.remindBeforeDeadline}
            onRemindBeforeChargeChange={setRemindBeforeCharge}
            onRemindBeforeDeadlineChange={(remindBeforeDeadline) => setState((previous) => ({ ...previous, remindBeforeDeadline }))}
          />
          <div className={styles.submitRow}>
            <button type="submit" className={styles.submitButton} disabled={submitting}>
              Guardar
            </button>
            {submitError && <p className={styles.submitError}>{submitError}</p>}
          </div>
          {id && (
            <div className={styles.deleteSection}>
              {confirmingDelete ? (
                <>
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
                </>
              ) : (
                <button type="button" className={styles.deleteButton} onClick={() => setConfirmingDelete(true)}>
                  Borrar gasto
                </button>
              )}
              {deleteError && <p className={styles.submitError}>{deleteError}</p>}
            </div>
          )}
        </div>
        <div className={styles.previewColumn}>
          <ExpenseFormPreview expense={preview} />
        </div>
      </form>
    </div>
  );
}

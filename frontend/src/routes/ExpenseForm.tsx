import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import { useNavigate, useParams } from "react-router";

import { ApiError } from "../api";
import { createExpense, previewExpense, type ExpenseInput } from "../api/expenses";
import type { AmountMode, CatalogItem, ExpenseKind, IntervalUnit, RecurringExpense } from "../api/types";
import Header from "../components/Header";
import styles from "./ExpenseForm.module.css";
import AmountModeFields from "./expenseForm/AmountModeFields";
import CatalogSearch from "./expenseForm/CatalogSearch";
import ExpenseFormPreview from "./expenseForm/ExpenseFormPreview";
import FrequencyFields from "./expenseForm/FrequencyFields";
import KindChips from "./expenseForm/KindChips";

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
  noticeAmount: number | null;
  noticeUnit: ExpenseInput["noticeUnit"];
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
  noticeAmount: null,
  noticeUnit: null,
};

function parseNumber(value: string): number | undefined {
  if (value.trim() === "") return undefined;
  const parsed = Number(value);
  return Number.isNaN(parsed) ? undefined : parsed;
}

function buildInput(state: FormState): ExpenseInput {
  const input: ExpenseInput = {
    name: state.name || undefined,
    kind: state.kind,
    amountMode: state.amountMode,
    intervalCount: parseNumber(state.intervalCount) ?? 1,
    intervalUnit: state.intervalUnit,
    anchorDate: state.anchorDate || undefined,
    catalogId: state.catalogId ?? undefined,
    noticeAmount: state.noticeAmount ?? undefined,
    noticeUnit: state.noticeUnit ?? undefined,
    activeMonths: state.useActiveMonths && state.intervalUnit !== "Year" ? state.activeMonths : undefined,
  };

  if (state.amountMode === "Approximate") {
    input.amountMin = parseNumber(state.amountMin);
    input.amountMax = parseNumber(state.amountMax);
  } else {
    input.amount = parseNumber(state.amount);
  }

  return input;
}

// Spec 12.1 item 7. D1 scope: the create path only — editing (spec's "Editar", reading an
// existing expense and PUT-ing changes) is mini-fase D2.
export default function ExpenseForm() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [state, setState] = useState<FormState>(INITIAL_STATE);
  const [preview, setPreview] = useState<RecurringExpense | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    const timeout = setTimeout(() => {
      previewExpense(buildInput(state))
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
      noticeAmount: item.notice?.amount ?? null,
      noticeUnit: item.notice?.unit ?? null,
    }));
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setSubmitError(null);
    setSubmitting(true);
    try {
      const created = await createExpense(buildInput(state));
      navigate(`/expenses/${created.id}`);
    } catch (error) {
      setSubmitError(error instanceof ApiError ? (error.detail ?? error.title ?? "No se pudo guardar.") : "No se pudo guardar.");
    } finally {
      setSubmitting(false);
    }
  }

  if (id) {
    return (
      <div className={styles.page}>
        <Header />
        <p className={styles.placeholder}>La edición de gastos llega en la mini-fase D2.</p>
      </div>
    );
  }

  return (
    <div className={styles.page}>
      <Header />
      <h1 className={styles.title}>Nuevo gasto</h1>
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
          <div className={styles.submitRow}>
            <button type="submit" className={styles.submitButton} disabled={submitting}>
              Guardar
            </button>
            {submitError && <p className={styles.submitError}>{submitError}</p>}
          </div>
        </div>
        <div className={styles.previewColumn}>
          <ExpenseFormPreview expense={preview} />
        </div>
      </form>
    </div>
  );
}

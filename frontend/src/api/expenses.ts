// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { api } from "./client";
import type {
  ChargeRecord,
  ExpenseStatus,
  ExpenseStatusFilter,
  RecurringExpense,
  RecurringExpenseDetail,
} from "./types";

// Fields accepted by POST/PUT /api/expenses — Api.es.md's "cuerpo mínimo" is `{ name, kind,
// amount }`, everything else is optional (defaults per spec 4.3, or filled from `catalogId`).
export type ExpenseInput = Partial<
  Pick<
    RecurringExpense,
    | "name"
    | "description"
    | "kind"
    | "intervalCount"
    | "intervalUnit"
    | "anchorDate"
    | "activeMonths"
    | "startDate"
    | "endDate"
    | "amountMode"
    | "amount"
    | "amountMin"
    | "amountMax"
    | "commitmentEndDate"
    | "earlyCancellationFee"
    | "promoEndDate"
    | "priceAfterPromo"
    | "trialEndDate"
    | "noticeAmount"
    | "noticeUnit"
    | "remindBeforeCharge"
    | "remindBeforeDeadline"
    | "accentColor"
    | "icon"
    | "catalogId"
  >
>;

// PUT /api/expenses/{id} needs the FULL body, unlike POST — a real asymmetry found verifying
// mini-fase C/D against the backend (RecurringExpenseUpdateRequest.cs has no optional field
// and, unlike the create request, no AmountMode/AmountMin/AmountMax at all: a Fixed/Variable
// expense's Amount can be edited here, but an Approximate one's AmountMin/AmountMax — and the
// mode itself — cannot, through this endpoint). ExpenseInput (above) stays a loose partial for
// previews; this type mirrors the update request's real shape so a caller can't compile a PUT
// that's missing a field the backend will 400 on.
export type ExpenseUpdateInput = Pick<
  RecurringExpense,
  | "name"
  | "description"
  | "kind"
  | "intervalCount"
  | "intervalUnit"
  | "anchorDate"
  | "activeMonths"
  | "startDate"
  | "endDate"
  | "amount"
  | "commitmentEndDate"
  | "earlyCancellationFee"
  | "promoEndDate"
  | "priceAfterPromo"
  | "trialEndDate"
  | "noticeAmount"
  | "noticeUnit"
  | "remindBeforeCharge"
  | "remindBeforeDeadline"
  | "accentColor"
  | "icon"
  | "catalogId"
>;

export function getExpenses(status: ExpenseStatusFilter = "active") {
  return api.get<RecurringExpense[]>(`/expenses?status=${status}`);
}

export function getExpense(id: number) {
  return api.get<RecurringExpenseDetail>(`/expenses/${id}`);
}

export function previewExpense(input: ExpenseInput) {
  return api.post<RecurringExpense>("/expenses/preview", input);
}

export function createExpense(input: ExpenseInput) {
  return api.post<RecurringExpenseDetail>("/expenses", input);
}

export function updateExpense(id: number, input: ExpenseUpdateInput) {
  return api.put<RecurringExpense>(`/expenses/${id}`, input);
}

// A pure passthrough — every field unchanged, for a caller that only wants to tweak one or
// two (e.g. Import's price-change prompt, spec 9.8: accept a detected price rise with a normal
// PUT). `ExpenseForm.tsx`'s own `buildUpdateInput` merges actual user edits in, so it isn't
// just this plus overrides — kept separate rather than forcing one to reuse the other.
export function expenseToUpdateInput(expense: RecurringExpenseDetail): ExpenseUpdateInput {
  return {
    name: expense.name,
    description: expense.description,
    kind: expense.kind,
    intervalCount: expense.intervalCount,
    intervalUnit: expense.intervalUnit,
    anchorDate: expense.anchorDate,
    activeMonths: expense.activeMonths,
    startDate: expense.startDate,
    endDate: expense.endDate,
    amount: expense.amount,
    commitmentEndDate: expense.commitmentEndDate,
    earlyCancellationFee: expense.earlyCancellationFee,
    promoEndDate: expense.promoEndDate,
    priceAfterPromo: expense.priceAfterPromo,
    trialEndDate: expense.trialEndDate,
    noticeAmount: expense.noticeAmount,
    noticeUnit: expense.noticeUnit,
    remindBeforeCharge: expense.remindBeforeCharge,
    remindBeforeDeadline: expense.remindBeforeDeadline,
    accentColor: expense.accentColor,
    icon: expense.icon,
    catalogId: expense.catalogId,
  };
}

export function setExpenseStatus(id: number, status: ExpenseStatus) {
  return api.post<RecurringExpense>(`/expenses/${id}/status`, { status });
}

export function deleteExpense(id: number) {
  return api.delete<void>(`/expenses/${id}`);
}

export function addCharge(id: number, charge: { date: string; amount: number }) {
  return api.post<ChargeRecord>(`/expenses/${id}/charges`, charge);
}

export function deleteCharge(id: number, chargeId: number) {
  return api.delete<void>(`/expenses/${id}/charges/${chargeId}`);
}

export function getExpenseCalendarUrl(id: number) {
  return api.url(`/expenses/${id}/calendar.ics`);
}

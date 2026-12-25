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

export function updateExpense(id: number, input: ExpenseInput) {
  return api.put<RecurringExpense>(`/expenses/${id}`, input);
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

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

// Mirrors docs/Api/Api.es.md — field names and shapes match the JSON the backend sends.

export type ExpenseKind =
  | "Subscription"
  | "Utility"
  | "Insurance"
  | "Tax"
  | "Fee"
  | "Loan"
  | "Other";

export type ExpenseStatus = "Active" | "Paused" | "Cancelled";

// Lowercase, unlike ExpenseStatus — Api.es.md: "El filtro `status` de `GET /api/expenses` es
// distinto: es un `string` normal... validado a mano en el controller, no con [EnumDataType]".
export type ExpenseStatusFilter = "active" | "paused" | "cancelled" | "all";

export type IntervalUnit = "Day" | "Week" | "Month" | "Year";

export type AmountMode = "Fixed" | "Variable" | "Approximate";

export type NoticeUnit = "Day" | "Week" | "Month";

export type ChargeSource = "Manual" | "BankImport" | "WallosImport" | "Demo";

export type UpcomingEventType = "CancellationDeadline" | "PromoEnd" | "TrialEnd" | "CommitmentEnd";

export interface CancellationDeadline {
  date: string;
  daysLeft: number;
  renewalDate: string;
}

export interface PriceChange {
  from: number;
  to: number;
  percent: number;
  fromDate: string;
  toDate: string;
}

// Calculation/UpcomingEvent.cs: one flat shape for all four types — only the fields that
// type actually uses are non-null (CancellationDeadline -> renewalDate/noticeAmount/
// noticeUnit; PromoEnd -> currentChargeAmount/priceAfterPromo; TrialEnd ->
// firstChargeAfterTrialAmount; CommitmentEnd -> earlyCancellationFee).
export interface UpcomingEvent {
  expenseId: number;
  expenseName: string;
  kind: ExpenseKind;
  accentColor: string;
  type: UpcomingEventType;
  date: string;
  daysLeft: number;
  renewalDate: string | null;
  noticeAmount: number | null;
  noticeUnit: NoticeUnit | null;
  currentChargeAmount: number | null;
  priceAfterPromo: number | null;
  firstChargeAfterTrialAmount: number | null;
  earlyCancellationFee: number | null;
}

// A single RecurringExpense, as returned by GET /api/expenses (list item) and as the base
// shape of GET /api/expenses/{id} (which adds charges/priceHistory/priceHistorySeries below).
export interface RecurringExpense {
  id: number;
  name: string;
  description: string;
  kind: ExpenseKind;
  status: ExpenseStatus;
  intervalCount: number;
  intervalUnit: IntervalUnit;
  anchorDate: string | null;
  activeMonths: number | null;
  startDate: string | null;
  endDate: string | null;
  amountMode: AmountMode;
  amount: number | null;
  amountMin: number | null;
  amountMax: number | null;
  commitmentEndDate: string | null;
  earlyCancellationFee: number | null;
  promoEndDate: string | null;
  priceAfterPromo: number | null;
  trialEndDate: string | null;
  noticeAmount: number | null;
  noticeUnit: NoticeUnit | null;
  remindBeforeCharge: boolean;
  remindBeforeDeadline: boolean;
  accentColor: string;
  icon: string;
  catalogId: string | null;
  isDemo: boolean;
  createdAt: string;
  updatedAt: string;
  isIncomplete: boolean;
  missingFields: string[];
  nextChargeDate: string | null;
  previousChargeDate: string | null;
  daysUntilNextCharge: number | null;
  cycleDays: number | null;
  cycleProgress: number | null;
  nextChargeAmount: number;
  isEstimate: boolean;
  chargesPerYear: number;
  annualCost: number;
  monthlyEquivalent: number;
  cancellationDeadline: CancellationDeadline | null;
  priceChange: PriceChange | null;
  totalPaid: number;
  inTrial: boolean;
  upcomingEvents: UpcomingEvent[];
}

export interface ChargeRecord {
  id: number;
  recurringExpenseId: number;
  date: string;
  amount: number;
  source: ChargeSource;
  bankConcept: string | null;
  isDemo: boolean;
  createdAt: string;
}

export interface PriceHistoryEntry {
  id: number;
  recurringExpenseId: number;
  oldPrice: number;
  newPrice: number;
  changedAt: string;
}

export interface PriceHistoryPoint {
  date: string;
  amount: number;
}

export interface RecurringExpenseDetail extends RecurringExpense {
  charges: ChargeRecord[];
  priceHistory: PriceHistoryEntry[];
  priceHistorySeries: PriceHistoryPoint[];
}

export interface AppSettings {
  paydayDay: number | null;
  paymentsPerYear: 12 | 14;
  extraPayMonths: number;
  reminderDaysBefore: number;
  reminderHour: number;
  isDemo: boolean;
}

export type UpdateSettingsRequest = Omit<AppSettings, "isDemo">;

export interface ExpenseSummaryByKind {
  kind: ExpenseKind;
  annual: number;
  monthly: number;
  expenses: { id: number; name: string; annual: number; monthly: number; accentColor: string }[];
}

export interface Next30Days {
  total: number;
  count: number;
  until: string;
}

export interface Summary {
  annualTotal: number;
  monthlyTotal: number;
  activeCount: number;
  incompleteCount: number;
  trialCount: number;
  inactiveCount: number;
  next30Days: Next30Days;
  monthlyToSetAside: number;
  byKind: ExpenseSummaryByKind[];
  upcomingEvents: UpcomingEvent[];
}

export interface ForecastCharge {
  date: string;
  expenseId: number;
  name: string;
  kind: ExpenseKind;
  amount: number;
  isEstimate: boolean;
  accentColor: string;
}

export interface ForecastMonth {
  year: number;
  month: number;
  from: string;
  to: string;
  isPartial: boolean;
  total: number;
  count: number;
  isMostExpensive: boolean;
}

export interface Payday {
  date: string;
  isExtraPay: boolean;
}

export interface PeriodTotal {
  until?: string;
  from?: string;
  to?: string;
  total: number;
  count: number;
  includesExtraPay?: boolean;
}

export interface HuchaItem {
  expenseId: number;
  name: string;
  nextDate: string;
  nextAmount: number;
  monthlyShare: number;
  shouldHaveSaved: number;
}

export interface Hucha {
  monthlyAmount: number;
  items: HuchaItem[];
}

export interface Forecast {
  charges: ForecastCharge[];
  months: ForecastMonth[];
  paydays: Payday[] | null;
  beforeNextPayday: PeriodTotal | null;
  betweenPaydays: PeriodTotal | null;
  hucha: Hucha;
}

export interface CatalogNotice {
  amount: number;
  unit: NoticeUnit;
}

export interface CatalogItem {
  id: string;
  name: string;
  aliases: string[];
  kind: ExpenseKind;
  intervalCount: number;
  intervalUnit: IntervalUnit;
  amountMode: AmountMode;
  activeMonths: number | null;
  notice: CatalogNotice | null;
  suggestIfMissing: boolean;
  accentColor: string;
  icon: string;
  bankPatterns: string[];
  verified: boolean;
}

// Import/ColumnMapping.cs's ImportConfidence — only two values (Low always implies
// needsConfirmation: true), unlike DetectionConfidence below.
export type MappingConfidence = "High" | "Low";

export interface ColumnMapping {
  dateColumn: number | null;
  conceptColumn: number | null;
  amountColumn: number | null;
  debitColumn: number | null;
  creditColumn: number | null;
  signColumn: number | null;
}

export interface ImportSampleRow {
  date: string | null;
  concept: string;
  amount: number | null;
}

export interface ImportFile {
  fileId: string;
  fileName: string;
  sheetName: string;
  sheets: string[];
  rowCount: number;
  dateFrom: string | null;
  dateTo: string | null;
  mapping: ColumnMapping;
  columns: string[];
  mappingConfidence: MappingConfidence;
  needsConfirmation: boolean;
  usedSavedProfile: boolean;
  sampleRows: ImportSampleRow[];
  skippedRows: number;
}

export interface ImportSession {
  importId: string;
  files: ImportFile[];
}

export type DetectionConfidence = "High" | "Medium" | "NotLikelyFixed";

export interface DetectionMovement {
  date: string;
  concept: string;
  amount: number;
}

export interface Detection {
  detectionId: string;
  name: string;
  kind: ExpenseKind;
  accentColor: string | null;
  icon: string | null;
  intervalCount: number;
  intervalUnit: IntervalUnit;
  amountMode: AmountMode;
  amount: number;
  anchorDate: string;
  activeMonthsSuggestion: number | null;
  confidence: DetectionConfidence;
  bankConcept: string;
  movements: DetectionMovement[];
  catalogId: string | null;
}

export interface AnnualSuggestions {
  coveredMonths: number;
  items: CatalogItem[];
}

export interface Detections {
  detections: Detection[];
  discarded: Detection[];
  annualSuggestions: AnnualSuggestions;
}

export interface CommitDetection {
  name: string;
  kind: ExpenseKind;
  accentColor: string | null;
  icon: string | null;
  intervalCount: number;
  intervalUnit: IntervalUnit;
  amountMode: AmountMode;
  amount: number;
  anchorDate: string;
  activeMonths: number | null;
  catalogId: string | null;
  movements: DetectionMovement[];
}

export interface CommitImportRequest {
  detections: CommitDetection[];
  acceptedAnnualCatalogIds: string[];
}

export interface PriceChangeCandidate {
  expenseId: number;
  currentAmount: number;
  newAmount: number;
}

export interface CommitImportResult {
  createdExpenseIds: number[];
  updatedExpenseIds: number[];
  priceChangeCandidates: PriceChangeCandidate[];
}

export interface WallosCandidate {
  name: string;
  kind: ExpenseKind;
  accentColor: string | null;
  icon: string | null;
  catalogId: string | null;
  intervalCount: number;
  intervalUnit: IntervalUnit;
  amount: number;
  anchorDate: string | null;
  status: ExpenseStatus;
  description: string;
  warnings: string[];
}

export interface WallosPreviewResult {
  candidates: WallosCandidate[];
}

export type WallosCommitCandidate = Omit<WallosCandidate, "warnings">;

export interface WallosCommitRequest {
  candidates: WallosCommitCandidate[];
}

export interface WallosCommitResult {
  createdExpenseIds: number[];
}

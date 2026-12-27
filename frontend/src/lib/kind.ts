// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { ExpenseKind } from "../api/types";

// Spec 12.3's engraving table doubles as the Spanish label for each kind.
export const KIND_LABELS: Record<ExpenseKind, string> = {
  Subscription: "Suscripción",
  Utility: "Suministro",
  Insurance: "Seguro",
  Tax: "Impuesto",
  Fee: "Cuota",
  Loan: "Préstamo",
  Other: "Otro",
};

export function kindLabel(kind: ExpenseKind): string {
  return KIND_LABELS[kind];
}

// Spec 4.2's enum order — used for the kind chips (mini-fase D).
export const ALL_EXPENSE_KINDS: ExpenseKind[] = [
  "Subscription",
  "Utility",
  "Insurance",
  "Tax",
  "Fee",
  "Loan",
  "Other",
];

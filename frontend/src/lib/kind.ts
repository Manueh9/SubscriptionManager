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

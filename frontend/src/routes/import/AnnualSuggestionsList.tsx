// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { AnnualSuggestions } from "../../api/types";
import { kindLabel } from "../../lib/kind";
import styles from "./DetectionsSection.module.css";

interface AnnualSuggestionsListProps {
  suggestions: AnnualSuggestions;
  selectedIds: Set<string>;
  onToggle: (catalogId: string) => void;
}

// Spec 12.1 item 2: "anuales sugeridos (sin importe, con el texto 'importe pendiente' al
// marcarlos)" — spec 9.7: catalog items likely missed because the statement covers less than
// 13 months. Accepting one creates an incomplete expense (no Amount/AnchorDate) — the "importe
// pendiente" note is the honest preview of that, not a placeholder that'll fill itself in.
export default function AnnualSuggestionsList({ suggestions, selectedIds, onToggle }: AnnualSuggestionsListProps) {
  if (suggestions.items.length === 0) return null;

  return (
    <div className={styles.section}>
      <p className="label">Anuales sugeridos</p>
      <p className={styles.hint}>
        El extracto cubre {suggestions.coveredMonths} mes{suggestions.coveredMonths === 1 ? "" : "es"} — puede que alguno de estos
        todavía no haya aparecido.
      </p>
      <div className={styles.list}>
        {suggestions.items.map((item) => (
          <label key={item.id} className={styles.annualRow}>
            <input type="checkbox" checked={selectedIds.has(item.id)} onChange={() => onToggle(item.id)} />
            <span className={styles.annualName}>
              {item.name} · {kindLabel(item.kind)}
            </span>
            {selectedIds.has(item.id) && <span className={styles.annualPending}>importe pendiente</span>}
          </label>
        ))}
      </div>
    </div>
  );
}

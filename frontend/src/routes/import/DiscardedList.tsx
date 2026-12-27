// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { Detection } from "../../api/types";
import styles from "./DetectionsSection.module.css";

interface DiscardedListProps {
  discarded: Detection[];
}

// Spec 12.1 item 2: "lista de 'probablemente no son gastos fijos'" — informational only, spec
// doesn't ask for a way to force one of these back in.
export default function DiscardedList({ discarded }: DiscardedListProps) {
  if (discarded.length === 0) return null;

  return (
    <div className={styles.section}>
      <p className="label">Probablemente no son gastos fijos</p>
      <div className={styles.list}>
        {discarded.map((detection) => (
          <div key={detection.detectionId} className={styles.discardedRow}>
            <span className={styles.discardedName}>{detection.name}</span>
            <span>patrón: {detection.bankConcept}</span>
            <span>
              {detection.movements.length} cargo{detection.movements.length === 1 ? "" : "s"}
            </span>
          </div>
        ))}
      </div>
    </div>
  );
}

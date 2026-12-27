// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import styles from "./ImportStepper.module.css";

export type ImportStep = "file" | "review" | "done";

const STEPS: { key: ImportStep; label: string }[] = [
  { key: "file", label: "Fichero" },
  { key: "review", label: "Revisar" },
  { key: "done", label: "Listo" },
];

// Spec 12.1 item 2: "Pasos Fichero → Revisar → Listo." A plain progress indicator — the steps
// aren't individually clickable, the flow only moves forward (upload, then commit).
export default function ImportStepper({ current }: { current: ImportStep }) {
  return (
    <div className={styles.stepper}>
      {STEPS.map((step, index) => (
        <span key={step.key} style={{ display: "contents" }}>
          {index > 0 && <span className={styles.arrow}>→</span>}
          <span className={step.key === current ? styles.stepActive : styles.step}>{step.label}</span>
        </span>
      ))}
    </div>
  );
}

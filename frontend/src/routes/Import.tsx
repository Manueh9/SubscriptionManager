// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";

import type { CommitImportResult, ImportSession } from "../api/types";
import Header from "../components/Header";
import styles from "./Import.module.css";
import ImportStepper, { type ImportStep } from "./import/ImportStepper";
import DoneStep from "./import/DoneStep";
import FileStep from "./import/FileStep";
import ReviewStep from "./import/ReviewStep";

// Spec 12.1 item 2. Now covers all three steps: Fichero (FileStep), Revisar (ReviewStep — the
// column-mapping tables from F1 plus the detected-charges review from F2), and Listo
// (DoneStep).
export default function Import() {
  const [step, setStep] = useState<ImportStep>("file");
  const [session, setSession] = useState<ImportSession | null>(null);
  const [result, setResult] = useState<CommitImportResult | null>(null);

  function handleSessionCreated(newSession: ImportSession) {
    setSession(newSession);
    setStep("review");
  }

  function handleCommitted(commitResult: CommitImportResult) {
    setResult(commitResult);
    setStep("done");
  }

  return (
    <div className={styles.page}>
      <Header />
      <div className={styles.header}>
        <h1 className={styles.title}>Importar</h1>
        <ImportStepper current={step} />
      </div>
      <div className={styles.content}>
        {step === "file" && <FileStep onSessionCreated={handleSessionCreated} />}
        {step === "review" && session && (
          <ReviewStep session={session} onSessionUpdated={setSession} onCommitted={handleCommitted} />
        )}
        {step === "done" && result && <DoneStep result={result} />}
      </div>
    </div>
  );
}

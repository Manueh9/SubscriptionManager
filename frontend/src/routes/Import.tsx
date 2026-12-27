import { useState } from "react";

import type { ImportSession } from "../api/types";
import Header from "../components/Header";
import styles from "./Import.module.css";
import ImportStepper, { type ImportStep } from "./import/ImportStepper";
import FileStep from "./import/FileStep";
import ReviewStep from "./import/ReviewStep";

// Spec 12.1 item 2. F1 scope: steps "Fichero" and "Revisar" — the detections list and "Listo"
// (mini-fase F2) still need the step state wired up here, not added yet.
export default function Import() {
  const [step, setStep] = useState<ImportStep>("file");
  const [session, setSession] = useState<ImportSession | null>(null);

  function handleSessionCreated(newSession: ImportSession) {
    setSession(newSession);
    setStep("review");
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
        {step === "review" && session && <ReviewStep session={session} onSessionUpdated={setSession} />}
      </div>
    </div>
  );
}

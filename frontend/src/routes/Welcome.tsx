import { useState } from "react";
import { Link, useNavigate } from "react-router";

import { ApiError } from "../api";
import { enableDemo } from "../api/demo";
import styles from "./Welcome.module.css";

const TRUST_ITEMS = [
  "Todo se guarda en tu ordenador",
  "Sin cuenta y sin conectar tu banco",
  "Código abierto (AGPL-3.0), sin telemetría",
  "Exporta todo cuando quieras",
];

// Spec 12.1 item 1 — shown by Home.tsx's own gate (spec: "se muestra si no hay gastos y no
// está la demo activa"), not reached by its own URL. H1 scope: the two primary paths (go to
// Import, or load the demo dataset) and the trust list; H2 adds "Traer tus datos de otra
// herramienta"'s real Wallos/backup sub-flow — for now that button just explains it's coming.
export default function Welcome() {
  const navigate = useNavigate();
  const [showOtherToolsNote, setShowOtherToolsNote] = useState(false);
  const [enablingDemo, setEnablingDemo] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleUseDemo() {
    setError(null);
    setEnablingDemo(true);
    try {
      await enableDemo();
      navigate("/");
    } catch (submitError) {
      setError(
        submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo activar la demo.") : "No se pudo activar la demo.",
      );
    } finally {
      setEnablingDemo(false);
    }
  }

  return (
    <div className={styles.page}>
      <p className={styles.logo}>Subscription Manager</p>
      <div className={styles.content}>
        <h1 className={styles.title}>Antes de nada, trae tus gastos</h1>
        <div className={styles.options}>
          <Link to="/import" className={styles.primaryOption}>
            Importar el extracto de tu banco
            <span className={styles.badge}>Recomendado</span>
          </Link>
          <button type="button" className={styles.secondaryOption} onClick={() => setShowOtherToolsNote(true)}>
            Traer tus datos de otra herramienta
          </button>
          {showOtherToolsNote && (
            <p className={styles.note}>Importar desde Wallos y restaurar una copia de seguridad llegan en la mini-fase H2.</p>
          )}
        </div>
        <button type="button" className={styles.demoLink} disabled={enablingDemo} onClick={handleUseDemo}>
          {enablingDemo ? "Cargando datos de ejemplo…" : "Prefiero verlo primero con datos de ejemplo"}
        </button>
        {error && <p className={styles.error}>{error}</p>}
      </div>
      <ul className={styles.trustList}>
        {TRUST_ITEMS.map((item) => (
          <li key={item} className={styles.trustItem}>
            {item}
          </li>
        ))}
      </ul>
    </div>
  );
}

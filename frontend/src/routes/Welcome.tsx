// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";
import { Link, useNavigate } from "react-router";

import { ApiError } from "../api";
import { enableDemo } from "../api/demo";
import BackupRestorePanel from "../components/BackupRestorePanel";
import dataToolStyles from "../components/DataToolPanels.module.css";
import WallosImportPanel from "../components/WallosImportPanel";
import styles from "./Welcome.module.css";

const TRUST_ITEMS = [
  "Todo se guarda en tu ordenador",
  "Sin cuenta y sin conectar tu banco",
  "Código abierto (AGPL-3.0), sin telemetría",
  "Exporta todo cuando quieras",
];

type OtherTool = "closed" | "choice" | "wallos" | "backup";

// Spec 12.1 item 1 — shown by Home.tsx's own gate (spec: "se muestra si no hay gastos y no
// está la demo activa"), not reached by its own URL.
export default function Welcome() {
  const navigate = useNavigate();
  const [otherTool, setOtherTool] = useState<OtherTool>("closed");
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
          {otherTool === "closed" ? (
            <>
              <button type="button" className={styles.secondaryOption} onClick={() => setOtherTool("choice")}>
                Traer tus datos de otra herramienta
              </button>
              <Link to="/expenses/new" className={styles.tertiaryOption}>
                Empezar de cero
              </Link>
            </>
          ) : (
            <div className={dataToolStyles.panel}>
              {otherTool === "choice" && (
                <div className={dataToolStyles.choiceRow}>
                  <button type="button" className={dataToolStyles.choiceButton} onClick={() => setOtherTool("wallos")}>
                    Importar desde Wallos
                  </button>
                  <button type="button" className={dataToolStyles.choiceButton} onClick={() => setOtherTool("backup")}>
                    Restaurar copia de seguridad
                  </button>
                </div>
              )}
              {otherTool === "wallos" && <WallosImportPanel onImported={() => navigate("/snapshot")} />}
              {otherTool === "backup" && <BackupRestorePanel onRestored={() => navigate("/")} />}
              <button type="button" className={dataToolStyles.backLink} onClick={() => setOtherTool("closed")}>
                Cancelar
              </button>
            </div>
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

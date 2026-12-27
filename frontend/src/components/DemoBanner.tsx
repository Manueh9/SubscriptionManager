// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";
import { useNavigate } from "react-router";

import { ApiError } from "../api";
import { disableDemo } from "../api/demo";
import styles from "./DemoBanner.module.css";

// Spec 12.2: "Banda de demo: 'Estás viendo datos de ejemplo · Salir de la demo'" — literal
// text, shown by Header.tsx whenever AppSettings.IsDemo is true, so it appears on every
// screen Header does without each one wiring it in separately.
export default function DemoBanner() {
  const navigate = useNavigate();
  const [exiting, setExiting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleExit() {
    setError(null);
    setExiting(true);
    try {
      await disableDemo();
      navigate("/");
    } catch (submitError) {
      setError(submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo salir de la demo.") : "No se pudo salir de la demo.");
      setExiting(false);
    }
  }

  return (
    <div className={styles.banner}>
      <span>Estás viendo datos de ejemplo</span>
      <button type="button" className={styles.exitButton} disabled={exiting} onClick={handleExit}>
        {exiting ? "Saliendo…" : "Salir de la demo"}
      </button>
      {error && <span>{error}</span>}
    </div>
  );
}

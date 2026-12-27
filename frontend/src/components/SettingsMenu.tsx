// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useState } from "react";
import { Link, useNavigate } from "react-router";

import { ApiError } from "../api";
import { getCalendarUrl } from "../api/calendar";
import { disableDemo } from "../api/demo";
import { getBackupUrl } from "../api/backup";
import type { AppSettings } from "../api/types";
import AboutPanel from "./settingsMenu/AboutPanel";
import PaydayEditor from "./settingsMenu/PaydayEditor";
import styles from "./settingsMenu/SettingsMenu.module.css";
import BackupRestorePanel from "./BackupRestorePanel";
import WallosImportPanel from "./WallosImportPanel";

type Section = "menu" | "payday" | "about" | "wallos" | "backup";

interface SettingsMenuProps {
  settings: AppSettings;
  onSettingsChanged: (settings: AppSettings) => void;
  onClose: () => void;
}

// Spec 12.2's "Menú de ajustes en la cabecera", with its 8 items. No design of its own — a
// plain dropdown under the header's own "Ajustes" button, built once (Header.tsx) instead of
// once per screen.
export default function SettingsMenu({ settings, onSettingsChanged, onClose }: SettingsMenuProps) {
  const navigate = useNavigate();
  const [section, setSection] = useState<Section>("menu");
  const [exitingDemo, setExitingDemo] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleExitDemo() {
    setError(null);
    setExitingDemo(true);
    try {
      await disableDemo();
      onClose();
      navigate("/");
    } catch (submitError) {
      setError(
        submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo salir de la demo.") : "No se pudo salir de la demo.",
      );
      setExitingDemo(false);
    }
  }

  function afterDataToolSuccess() {
    onClose();
    navigate("/");
  }

  return (
    <div className={styles.wrapper}>
      {section === "payday" && (
        <PaydayEditor
          settings={settings}
          onBack={() => setSection("menu")}
          onSaved={(updated) => {
            onSettingsChanged(updated);
            setSection("menu");
          }}
        />
      )}
      {section === "about" && <AboutPanel onBack={() => setSection("menu")} />}
      {section === "wallos" && (
        <div className={styles.section}>
          <button type="button" className={styles.backLink} onClick={() => setSection("menu")}>
            ← Atrás
          </button>
          <WallosImportPanel onImported={afterDataToolSuccess} />
        </div>
      )}
      {section === "backup" && (
        <div className={styles.section}>
          <button type="button" className={styles.backLink} onClick={() => setSection("menu")}>
            ← Atrás
          </button>
          <BackupRestorePanel onRestored={afterDataToolSuccess} />
        </div>
      )}
      {section === "menu" && (
        <ul className={styles.list}>
          <li>
            <button type="button" className={styles.item} onClick={() => setSection("payday")}>
              Nómina
            </button>
          </li>
          <li>
            <a className={styles.item} href={getCalendarUrl()}>
              Descargar calendario
            </a>
          </li>
          <li>
            <Link to="/import" className={styles.item} onClick={onClose}>
              Importar extracto
            </Link>
          </li>
          <li>
            <a className={styles.item} href={getBackupUrl()}>
              Exportar copia
            </a>
          </li>
          <li>
            <button type="button" className={styles.item} onClick={() => setSection("backup")}>
              Restaurar copia
            </button>
          </li>
          <li>
            <button type="button" className={styles.item} onClick={() => setSection("wallos")}>
              Importar desde Wallos
            </button>
          </li>
          {settings.isDemo && (
            <li>
              <button type="button" className={styles.itemDanger} disabled={exitingDemo} onClick={handleExitDemo}>
                {exitingDemo ? "Saliendo…" : "Salir de la demo"}
              </button>
            </li>
          )}
          <li>
            <button type="button" className={styles.item} onClick={() => setSection("about")}>
              Acerca de
            </button>
          </li>
        </ul>
      )}
      {error && <p className={styles.error}>{error}</p>}
    </div>
  );
}

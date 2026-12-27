// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { APP_VERSION, LICENSE_LABEL, SOURCE_CODE_URL } from "../../lib/appInfo";
import styles from "./SettingsMenu.module.css";

interface AboutPanelProps {
  onBack: () => void;
}

// Spec 16.4: "El menú 'Acerca de' muestra la versión, 'Licencia: AGPL-3.0-or-later' y un
// enlace 'Código fuente' a la URL del repositorio" — "es solo un enlace que abre el navegador:
// no hace ninguna petición desde la app", so a plain external <a>, not a fetch of any kind.
export default function AboutPanel({ onBack }: AboutPanelProps) {
  return (
    <div className={styles.section}>
      <button type="button" className={styles.backLink} onClick={onBack}>
        ← Atrás
      </button>
      <p className={styles.aboutName}>Subscription Manager</p>
      <p className={styles.aboutLine}>Versión {APP_VERSION}</p>
      <p className={styles.aboutLine}>Licencia: {LICENSE_LABEL}</p>
      <a className={styles.sourceLink} href={SOURCE_CODE_URL} target="_blank" rel="noreferrer">
        Código fuente
      </a>
    </div>
  );
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useState } from "react";
import { Link, NavLink } from "react-router";

import { getSettings } from "../api/settings";
import type { AppSettings } from "../api/types";
import DemoBanner from "./DemoBanner";
import styles from "./Header.module.css";
import SettingsMenu from "./SettingsMenu";

// Dashboard.es.md § 4.1, adapted per spec 12.3: only Resumen and Previsión — no
// "Suscripciones"/"Categorías", those screens don't exist in this app. Spec 12.2 adds the
// settings menu and the demo banner here, so every screen that renders Header gets both for
// free instead of wiring them in one by one.
export default function Header() {
  const [settings, setSettings] = useState<AppSettings | null>(null);
  const [menuOpen, setMenuOpen] = useState(false);

  useEffect(() => {
    let cancelled = false;
    getSettings().then((data) => {
      if (!cancelled) setSettings(data);
    });
    return () => {
      cancelled = true;
    };
  }, []);

  return (
    <>
      {settings?.isDemo && <DemoBanner />}
      <header className={styles.header}>
        <Link to="/" className={styles.logo}>
          Subscription Manager
        </Link>
        <nav className={styles.nav}>
          <NavLink to="/" end className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Resumen
          </NavLink>
          <NavLink to="/forecast" className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}>
            Previsión
          </NavLink>
          <Link to="/expenses/new" className={styles.newExpenseButton}>
            Nuevo gasto
          </Link>
          <div className={styles.settingsWrapper}>
            <button type="button" className={styles.settingsButton} onClick={() => setMenuOpen((open) => !open)}>
              Ajustes
            </button>
            {menuOpen && settings && (
              <SettingsMenu settings={settings} onSettingsChanged={setSettings} onClose={() => setMenuOpen(false)} />
            )}
          </div>
        </nav>
      </header>
    </>
  );
}

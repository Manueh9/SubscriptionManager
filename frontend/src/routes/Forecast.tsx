// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useState } from "react";

import { getForecast } from "../api/forecast";
import { getSettings } from "../api/settings";
import type { AppSettings, Forecast as ForecastData } from "../api/types";
import Header from "../components/Header";
import styles from "./Forecast.module.css";
import ForecastTimeline from "./forecast/ForecastTimeline";
import HuchaPanel from "./forecast/HuchaPanel";
import PaydayPanels from "./forecast/PaydayPanels";
import PaydaySetup from "./forecast/PaydaySetup";

// Spec 12.1 item 6. No design of its own (Dashboard.es.md is Resumen-only) — the layout
// follows spec 5.8/5.9 and 12.1's own bullet list directly, same approach as Detail (C).
export default function Forecast() {
  const [forecast, setForecast] = useState<ForecastData | null>(null);
  const [settings, setSettings] = useState<AppSettings | null>(null);

  useEffect(() => {
    let cancelled = false;
    getForecast().then((data) => {
      if (!cancelled) setForecast(data);
    });
    getSettings().then((data) => {
      if (!cancelled) setSettings(data);
    });
    return () => {
      cancelled = true;
    };
  }, []);

  function handlePaydaySaved(updatedSettings: AppSettings) {
    setSettings(updatedSettings);
    getForecast().then(setForecast);
  }

  if (!forecast || !settings) {
    return (
      <div className={styles.page}>
        <Header />
        <p className={styles.loading}>Cargando…</p>
      </div>
    );
  }

  return (
    <div className={styles.page}>
      <Header />
      <h1 className={styles.title}>Previsión</h1>
      <div className={styles.content}>
        {forecast.paydays === null ? (
          <PaydaySetup settings={settings} onSaved={handlePaydaySaved} />
        ) : (
          <PaydayPanels beforeNextPayday={forecast.beforeNextPayday!} betweenPaydays={forecast.betweenPaydays!} />
        )}
        <ForecastTimeline months={forecast.months} paydays={forecast.paydays} />
        <HuchaPanel hucha={forecast.hucha} />
      </div>
    </div>
  );
}

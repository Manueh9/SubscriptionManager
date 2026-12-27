// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useState } from "react";

import { getExpenses } from "../api/expenses";
import { getSettings } from "../api/settings";
import Summary from "./Summary";
import Welcome from "./Welcome";

type Check = "loading" | "welcome" | "summary";

// Spec 12.1 item 1: "Se muestra [Bienvenida] si no hay gastos y no está la demo activa." The
// root route (`/`) needs to decide between Welcome and Summary before rendering either — this
// is that gate, not a screen of its own. `status=all` (not the default "active") so a paused
// or cancelled leftover still counts as "hay gastos" and skips Welcome.
export default function Home() {
  const [check, setCheck] = useState<Check>("loading");

  useEffect(() => {
    let cancelled = false;
    Promise.all([getExpenses("all"), getSettings()]).then(([expenses, settings]) => {
      if (cancelled) return;
      setCheck(expenses.length === 0 && !settings.isDemo ? "welcome" : "summary");
    });
    return () => {
      cancelled = true;
    };
  }, []);

  if (check === "loading") return null;
  return check === "welcome" ? <Welcome /> : <Summary />;
}

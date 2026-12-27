// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { IntervalUnit } from "../api/types";

// Spec 4.2's enum label column.
export const INTERVAL_UNIT_LABELS: Record<IntervalUnit, string> = {
  Day: "días",
  Week: "semanas",
  Month: "meses",
  Year: "años",
};

export const ALL_INTERVAL_UNITS: IntervalUnit[] = ["Day", "Week", "Month", "Year"];

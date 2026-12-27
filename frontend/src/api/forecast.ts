// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { api } from "./client";
import type { Forecast } from "./types";

export function getForecast(days = 90) {
  return api.get<Forecast>(`/forecast?days=${days}`);
}

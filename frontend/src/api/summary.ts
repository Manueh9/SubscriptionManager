// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { api } from "./client";
import type { Summary } from "./types";

export function getSummary() {
  return api.get<Summary>("/summary");
}

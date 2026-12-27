// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { api } from "./client";
import type { AppSettings, UpdateSettingsRequest } from "./types";

export function getSettings() {
  return api.get<AppSettings>("/settings");
}

export function updateSettings(input: UpdateSettingsRequest) {
  return api.put<AppSettings>("/settings", input);
}

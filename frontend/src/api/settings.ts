import { api } from "./client";
import type { AppSettings, UpdateSettingsRequest } from "./types";

export function getSettings() {
  return api.get<AppSettings>("/settings");
}

export function updateSettings(input: UpdateSettingsRequest) {
  return api.put<AppSettings>("/settings", input);
}

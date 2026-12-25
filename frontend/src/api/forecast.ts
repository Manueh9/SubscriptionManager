import { api } from "./client";
import type { Forecast } from "./types";

export function getForecast(days = 90) {
  return api.get<Forecast>(`/forecast?days=${days}`);
}

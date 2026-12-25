import { api } from "./client";
import type { Summary } from "./types";

export function getSummary() {
  return api.get<Summary>("/summary");
}

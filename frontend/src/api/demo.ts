import { api } from "./client";

export function enableDemo() {
  return api.post<void>("/demo");
}

export function disableDemo() {
  return api.delete<void>("/demo");
}

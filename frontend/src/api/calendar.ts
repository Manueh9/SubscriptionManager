import { api } from "./client";

export function getCalendarUrl() {
  return api.url("/calendar.ics");
}

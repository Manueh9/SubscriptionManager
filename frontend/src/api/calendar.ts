// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { api } from "./client";

export function getCalendarUrl() {
  return api.url("/calendar.ics");
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { api } from "./client";

export function enableDemo() {
  return api.post<void>("/demo");
}

export function disableDemo() {
  return api.delete<void>("/demo");
}

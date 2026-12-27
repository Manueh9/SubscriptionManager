// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { api } from "./client";

export function getBackupUrl() {
  return api.url("/backup");
}

export function restoreBackup(file: File) {
  const form = new FormData();
  form.append("file", file);
  return api.postForm<void>("/backup/restore", form);
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { api } from "./client";
import type { WallosCommitRequest, WallosCommitResult, WallosPreviewResult } from "./types";

export function previewWallos(file: File) {
  const form = new FormData();
  form.append("file", file);
  return api.postForm<WallosPreviewResult>("/import/wallos/preview", form);
}

export function commitWallos(request: WallosCommitRequest) {
  return api.post<WallosCommitResult>("/import/wallos/commit", request);
}

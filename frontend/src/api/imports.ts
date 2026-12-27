// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { api } from "./client";
import type {
  CommitImportRequest,
  CommitImportResult,
  Detections,
  ImportFile,
  ImportSession,
} from "./types";

export function createImportSession(file: File) {
  const form = new FormData();
  form.append("file", file);
  return api.postForm<ImportSession>("/imports", form);
}

export function addImportFile(importId: string, file: File) {
  const form = new FormData();
  form.append("file", file);
  return api.postForm<ImportSession>(`/imports/${importId}/files`, form);
}

export function updateImportMapping(
  importId: string,
  fileId: string,
  input: Partial<Pick<ImportFile, "sheetName" | "mapping">>,
) {
  return api.put<ImportFile>(`/imports/${importId}/files/${fileId}/mapping`, input);
}

export function getImportDetections(importId: string) {
  return api.get<Detections>(`/imports/${importId}/detections`);
}

export function commitImport(importId: string, request: CommitImportRequest) {
  return api.post<CommitImportResult>(`/imports/${importId}/commit`, request);
}

export function cancelImport(importId: string) {
  return api.delete<void>(`/imports/${importId}`);
}

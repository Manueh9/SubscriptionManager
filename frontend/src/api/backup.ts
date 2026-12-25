import { api } from "./client";

export function getBackupUrl() {
  return api.url("/backup");
}

export function restoreBackup(file: File) {
  const form = new FormData();
  form.append("file", file);
  return api.postForm<void>("/backup/restore", form);
}

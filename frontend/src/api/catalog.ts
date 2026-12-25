import { api } from "./client";
import type { CatalogItem } from "./types";

export function searchCatalog(q?: string) {
  return api.get<CatalogItem[]>(q ? `/catalog?q=${encodeURIComponent(q)}` : "/catalog");
}

export function getCatalogItem(id: string) {
  return api.get<CatalogItem>(`/catalog/${id}`);
}

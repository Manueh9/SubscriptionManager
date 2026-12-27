// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useState } from "react";

import { searchCatalog } from "../../api/catalog";
import type { CatalogItem } from "../../api/types";
import { kindLabel } from "../../lib/kind";
import styles from "./CatalogSearch.module.css";

interface CatalogSearchProps {
  value: string;
  onQueryChange: (query: string) => void;
  onSelect: (item: CatalogItem) => void;
}

// Spec 12.1 item 7's "buscador de catálogo" — GET /api/catalog?q=, spec 10.4: picking a result
// autofills kind, interval, amount mode, active months, notice, color and icon (handled by the
// caller's onSelect; the search box itself just finds the item).
export default function CatalogSearch({ value, onQueryChange, onSelect }: CatalogSearchProps) {
  const [results, setResults] = useState<CatalogItem[]>([]);
  const [open, setOpen] = useState(false);

  useEffect(() => {
    // An empty query schedules no fetch at all — `results` is simply not shown below (gated
    // on `value` being non-empty), rather than resetting it here just to satisfy that case.
    if (value.trim().length === 0) return;
    let cancelled = false;
    const timeout = setTimeout(() => {
      searchCatalog(value).then((items) => {
        if (!cancelled) setResults(items);
      });
    }, 250);
    return () => {
      cancelled = true;
      clearTimeout(timeout);
    };
  }, [value]);

  return (
    <div className={styles.wrapper}>
      <input
        className={styles.input}
        type="text"
        placeholder="Busca un servicio conocido…"
        value={value}
        onChange={(event) => {
          onQueryChange(event.target.value);
          setOpen(true);
        }}
        onFocus={() => setOpen(true)}
        onBlur={() => setTimeout(() => setOpen(false), 150)}
      />
      {open && value.trim().length > 0 && results.length > 0 && (
        <ul className={styles.results}>
          {results.map((item) => (
            <li key={item.id}>
              {/* onMouseDown, not onClick: fires before the input's onBlur closes this list */}
              <button
                type="button"
                className={styles.result}
                onMouseDown={() => {
                  onSelect(item);
                  setOpen(false);
                }}
              >
                <span className={styles.resultName}>{item.name}</span>
                <span className={styles.resultKind}>{kindLabel(item.kind)}</span>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

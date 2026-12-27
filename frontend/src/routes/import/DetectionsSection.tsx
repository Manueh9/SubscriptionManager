// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useState } from "react";

import { ApiError } from "../../api";
import { commitImport, getImportDetections } from "../../api/imports";
import type { CommitDetection, CommitImportResult, Detections } from "../../api/types";
import { estimateMonthlyEquivalent } from "../../lib/chargesPerYear";
import { formatCurrency } from "../../lib/format";
import styles from "./DetectionsSection.module.css";
import AnnualSuggestionsList from "./AnnualSuggestionsList";
import DetectionRow, { type DetectionEdit } from "./DetectionRow";
import DiscardedList from "./DiscardedList";

interface DetectionsSectionProps {
  importId: string;
  onCommitted: (result: CommitImportResult) => void;
}

// Spec 12.1 item 2's "Revisar" step, second half (the mapping tables are the first — F1):
// detected charges, discarded ones, suggested annuals, and the "Listo" button (spec 9.8's
// commit). Detections aren't stored between requests (spec 9.6 runs fresh every GET), so this
// fetches once on mount and offers a manual refresh for after a mapping correction, rather
// than re-fetching (and resetting every selection/edit) on every keystroke in F1's tables.
export default function DetectionsSection({ importId, onCommitted }: DetectionsSectionProps) {
  const [detections, setDetections] = useState<Detections | null>(null);
  const [loading, setLoading] = useState(true);
  const [selectedIds, setSelectedIds] = useState<Set<string>>(new Set());
  const [edits, setEdits] = useState<Record<string, DetectionEdit>>({});
  const [selectedAnnualIds, setSelectedAnnualIds] = useState<Set<string>>(new Set());
  const [committing, setCommitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  // Bumped by the "Volver a analizar" button — detections aren't stored between requests
  // (spec 9.6 runs fresh every GET), so a manual refresh is just a re-run of the same fetch,
  // triggered as a dependency change rather than a direct call from an event handler.
  const [reloadToken, setReloadToken] = useState(0);

  useEffect(() => {
    let cancelled = false;
    // Everything here runs inside the promise chain, never synchronously in the effect body
    // itself — `loading`/`error` are set from the button that triggers a reload (below), not
    // from here, so there's nothing for this effect to do but synchronize with the fetch.
    getImportDetections(importId)
      .then((result) => {
        if (cancelled) return;
        setDetections(result);
        setSelectedIds(new Set(result.detections.map((detection) => detection.detectionId)));
        setEdits({});
        setError(null);
      })
      .catch((loadError) => {
        if (cancelled) return;
        setError(
          loadError instanceof ApiError ? (loadError.detail ?? loadError.title ?? "No se pudieron buscar los cobros.") : "No se pudieron buscar los cobros.",
        );
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [importId, reloadToken]);

  function handleRetry() {
    setLoading(true);
    setReloadToken((token) => token + 1);
  }

  function toggleDetection(id: string) {
    setSelectedIds((previous) => {
      const next = new Set(previous);
      if (next.has(id)) {
        next.delete(id);
      } else {
        next.add(id);
      }
      return next;
    });
  }

  function toggleAnnual(catalogId: string) {
    setSelectedAnnualIds((previous) => {
      const next = new Set(previous);
      if (next.has(catalogId)) {
        next.delete(catalogId);
      } else {
        next.add(catalogId);
      }
      return next;
    });
  }

  function updateEdit(id: string, patch: DetectionEdit) {
    setEdits((previous) => ({ ...previous, [id]: { ...previous[id], ...patch } }));
  }

  async function handleCommit() {
    if (!detections) return;
    setCommitting(true);
    setError(null);
    try {
      const commitDetections: CommitDetection[] = detections.detections
        .filter((detection) => selectedIds.has(detection.detectionId))
        .map((detection) => {
          const edit = edits[detection.detectionId] ?? {};
          return {
            name: edit.name ?? detection.name,
            kind: edit.kind ?? detection.kind,
            accentColor: detection.accentColor,
            icon: detection.icon,
            intervalCount: detection.intervalCount,
            intervalUnit: detection.intervalUnit,
            amountMode: detection.amountMode,
            amount: edit.amount ?? detection.amount,
            anchorDate: detection.anchorDate,
            activeMonths: detection.activeMonthsSuggestion,
            catalogId: detection.catalogId,
            movements: detection.movements,
          };
        });

      const result = await commitImport(importId, {
        detections: commitDetections,
        acceptedAnnualCatalogIds: Array.from(selectedAnnualIds),
      });
      onCommitted(result);
    } catch (submitError) {
      setError(
        submitError instanceof ApiError ? (submitError.detail ?? submitError.title ?? "No se pudo confirmar la importación.") : "No se pudo confirmar la importación.",
      );
    } finally {
      setCommitting(false);
    }
  }

  if (loading) {
    return <p className={styles.hint}>Buscando cobros recurrentes…</p>;
  }

  if (!detections) {
    return (
      <div className={styles.section}>
        {error && <p className={styles.error}>{error}</p>}
        <button type="button" className={styles.refreshButton} onClick={handleRetry}>
          Reintentar
        </button>
      </div>
    );
  }

  const totalMonthly = detections.detections
    .filter((detection) => selectedIds.has(detection.detectionId))
    .reduce((sum, detection) => {
      const edit = edits[detection.detectionId] ?? {};
      const amount = edit.amount ?? detection.amount;
      return sum + estimateMonthlyEquivalent(amount, detection.intervalCount, detection.intervalUnit, detection.activeMonthsSuggestion);
    }, 0);

  return (
    <div className={styles.section}>
      <button type="button" className={styles.refreshButton} onClick={handleRetry}>
        Volver a analizar
      </button>

      <div className={styles.section}>
        <p className="label">Cobros detectados</p>
        {detections.detections.length === 0 ? (
          <p className={styles.hint}>No se ha detectado ningún cobro recurrente todavía.</p>
        ) : (
          <div className={styles.list}>
            {detections.detections.map((detection) => (
              <DetectionRow
                key={detection.detectionId}
                detection={detection}
                checked={selectedIds.has(detection.detectionId)}
                edit={edits[detection.detectionId] ?? {}}
                onCheckedChange={() => toggleDetection(detection.detectionId)}
                onEditChange={(patch) => updateEdit(detection.detectionId, patch)}
              />
            ))}
          </div>
        )}
      </div>

      <DiscardedList discarded={detections.discarded} />
      <AnnualSuggestionsList suggestions={detections.annualSuggestions} selectedIds={selectedAnnualIds} onToggle={toggleAnnual} />

      <div className={styles.footer}>
        <div className={styles.footerTotal}>
          <p className={`${styles.footerAmount} tabular-nums`}>{formatCurrency(totalMonthly)}</p>
          <p className={styles.footerCaption}>total mensual de lo marcado</p>
        </div>
        <button type="button" className={styles.commitButton} disabled={committing} onClick={handleCommit}>
          {committing ? "Añadiendo…" : "Añadir"}
        </button>
      </div>
      {error && <p className={styles.error}>{error}</p>}
    </div>
  );
}

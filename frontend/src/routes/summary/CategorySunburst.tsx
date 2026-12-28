// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useMemo, useRef, useState } from "react";
import gsap from "gsap";

import type { ExpenseSummaryByKind } from "../../api/types";
import type { Period } from "../../components/PeriodToggle";
import { chartPalette, lighten, rgbToCss } from "../../lib/colors";
import { arcSlicePath, computeSlices } from "../../lib/donutGeometry";
import { formatCurrency, formatPercent } from "../../lib/format";
import { kindLabel } from "../../lib/kind";
import styles from "./CategorySunburst.module.css";

const SIZE = 236;
const CENTER = SIZE / 2;
const INNER_R1 = 0.44 * CENTER;
const INNER_R2 = 0.69 * CENTER;
const OUTER_R1 = 0.72 * CENTER;
const OUTER_R2 = CENTER;
const INNER_GAP_DEG = 0.8;
const OUTER_GAP_DEG = 0.6;

type ExpenseSlice = ExpenseSummaryByKind["expenses"][number];

type Highlight =
  | { type: "kind"; kindIndex: number }
  | { type: "expense"; kindIndex: number; expenseIndex: number };

interface CategorySunburstProps {
  byKind: ExpenseSummaryByKind[];
  period: Period;
  total: number;
}

// Dashboard.es.md § 4.5, adapted per spec 12.3: "Por categoría" -> "Por tipo de gasto" — the
// inner ring is one slice per kind, the outer ring subdivides each into its own expenses.
export default function CategorySunburst({ byKind, period, total }: CategorySunburstProps) {
  const [highlight, setHighlight] = useState<Highlight | null>(null);
  const groupRef = useRef<SVGGElement>(null);

  const kindAmount = (kind: ExpenseSummaryByKind) => (period === "month" ? kind.monthly : kind.annual);
  const expenseAmount = (expense: ExpenseSlice) => (period === "month" ? expense.monthly : expense.annual);

  const palette = useMemo(() => chartPalette(byKind.length), [byKind.length]);
  const innerSlices = useMemo(
    () => computeSlices(byKind.map(kindAmount), INNER_GAP_DEG),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [byKind, period],
  );

  useEffect(() => {
    const group = groupRef.current;
    if (!group) return;
    const slices = group.querySelectorAll("path");

    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      gsap.set(group, { rotate: 0, scale: 1, transformOrigin: "50% 50%" });
      gsap.set(slices, { opacity: 1 });
      return;
    }

    const timeline = gsap.timeline();
    timeline.fromTo(
      group,
      { rotate: -70, scale: 0.82, transformOrigin: "50% 50%" },
      { rotate: 0, scale: 1, duration: 1.6, ease: "power3.out" },
    );
    // A simplified stand-in for § 4.5's literal "slices grow from 0°": fading each slice in
    // with a slight stagger reads as the same kind of reveal, without needing to animate the
    // arc paths' own `d` geometry frame by frame.
    timeline.fromTo(slices, { opacity: 0 }, { opacity: 1, duration: 0.5, ease: "power2.out", stagger: 0.02 }, 0);

    return () => {
      timeline.kill();
    };
  }, [byKind.length]);

  if (byKind.length === 0) return null;

  function isDimmed(target: Highlight): boolean {
    if (!highlight) return false;
    // Hovering a kind (legend, or its own inner-ring slice) keeps that whole category lit up,
    // inner slice and every one of its expenses in the outer ring — only other kinds dim.
    if (highlight.type === "kind") return highlight.kindIndex !== target.kindIndex;
    // Hovering one expense in the outer ring: its own slice stays lit, and so does its kind's
    // inner slice (same category, same angular position) — every other expense dims, including
    // siblings under the same kind, since only this one expense is "selected".
    if (target.type === "kind") return target.kindIndex !== highlight.kindIndex;
    return highlight.kindIndex !== target.kindIndex || highlight.expenseIndex !== target.expenseIndex;
  }

  const centerContent = (() => {
    if (!highlight) {
      return { label: "Total", amount: total, subtitle: period === "month" ? "al mes" : "al año" };
    }
    const kind = byKind[highlight.kindIndex];
    if (highlight.type === "kind") {
      const amount = kindAmount(kind);
      const percent = total > 0 ? (amount / total) * 100 : 0;
      return { label: kindLabel(kind.kind), amount, subtitle: formatPercent(percent) };
    }
    const expense = kind.expenses[highlight.expenseIndex];
    const amount = expenseAmount(expense);
    const percent = total > 0 ? (amount / total) * 100 : 0;
    return { label: expense.name, amount, subtitle: `${formatPercent(percent)} · ${kindLabel(kind.kind)}` };
  })();

  return (
    <div className={styles.wrapper}>
      <div className={styles.titleRow}>
        <p className={styles.title}>Por tipo de gasto</p>
        <p className={styles.note}>anillo exterior: cada gasto</p>
      </div>
      <div className={styles.row}>
        <div className={styles.chartBox}>
          <svg
            viewBox={`0 0 ${SIZE} ${SIZE}`}
            width={SIZE}
            height={SIZE}
            className={styles.chart}
            role="img"
            aria-label="Gasto por tipo"
            onMouseLeave={() => setHighlight(null)}
          >
            <g ref={groupRef}>
              {byKind.map((kind, kindIndex) => (
                <path
                  key={kind.kind}
                  className={styles.slice}
                  d={arcSlicePath(
                    CENTER,
                    CENTER,
                    INNER_R1,
                    INNER_R2,
                    innerSlices[kindIndex].start,
                    innerSlices[kindIndex].end,
                  )}
                  fill={rgbToCss(palette[kindIndex])}
                  // Inline `style`, not the `opacity` attribute: the entrance animation below
                  // leaves `style.opacity` set on every slice once it finishes (GSAP doesn't
                  // clear it), and inline style always wins over a presentation attribute in
                  // SVG — the attribute would keep updating on hover with no visible effect.
                  style={{ opacity: isDimmed({ type: "kind", kindIndex }) ? 0.2 : 1 }}
                  onMouseEnter={() => setHighlight({ type: "kind", kindIndex })}
                />
              ))}
              {byKind.map((kind, kindIndex) => {
                const span = innerSlices[kindIndex];
                const subSlices = computeSlices(
                  kind.expenses.map(expenseAmount),
                  OUTER_GAP_DEG,
                  span.start,
                  span.end,
                );
                return kind.expenses.map((expense, expenseIndex) => (
                  <path
                    key={expense.id}
                    className={styles.slice}
                    d={arcSlicePath(
                      CENTER,
                      CENTER,
                      OUTER_R1,
                      OUTER_R2,
                      subSlices[expenseIndex].start,
                      subSlices[expenseIndex].end,
                    )}
                    fill={rgbToCss(
                      lighten(
                        palette[kindIndex],
                        kind.expenses.length > 1 ? (expenseIndex / (kind.expenses.length - 1)) * 0.6 : 0,
                      ),
                    )}
                    style={{ opacity: isDimmed({ type: "expense", kindIndex, expenseIndex }) ? 0.2 : 1 }}
                    onMouseEnter={() => setHighlight({ type: "expense", kindIndex, expenseIndex })}
                  />
                ));
              })}
            </g>
          </svg>
          <div className={styles.center}>
            <p className={styles.centerLabel}>{centerContent.label}</p>
            <p className={`${styles.centerAmount} tabular-nums`}>{formatCurrency(centerContent.amount)}</p>
            <p className={styles.centerSubtitle}>{centerContent.subtitle}</p>
          </div>
        </div>
        <ul className={styles.legend}>
          {byKind.map((kind, kindIndex) => (
            <li key={kind.kind}>
              <button
                type="button"
                className={styles.legendRow}
                style={{ opacity: isDimmed({ type: "kind", kindIndex }) ? 0.5 : 1 }}
                onMouseEnter={() => setHighlight({ type: "kind", kindIndex })}
                onMouseLeave={() => setHighlight(null)}
              >
                <span className={styles.legendDot} style={{ background: rgbToCss(palette[kindIndex]) }} />
                <span className={styles.legendName}>{kindLabel(kind.kind)}</span>
                <span className={`${styles.legendAmount} tabular-nums`}>{formatCurrency(kindAmount(kind))}</span>
              </button>
            </li>
          ))}
        </ul>
      </div>
    </div>
  );
}

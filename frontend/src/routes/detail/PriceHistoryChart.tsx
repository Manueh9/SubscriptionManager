// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useRef } from "react";
import gsap from "gsap";

import type { PriceHistoryPoint } from "../../api/types";
import { withOpacity } from "../../lib/engraving";
import styles from "./PriceHistoryChart.module.css";

const WIDTH = 320;
const HEIGHT = 120;
const PADDING = 10;

interface PriceHistoryChartProps {
  points: PriceHistoryPoint[];
  accentColor: string;
}

// Spec 5.6: "priceHistorySeries es la lista de cobros (fecha e importe) para el gráfico del
// detalle" — the one place that series actually feeds a chart. A plain line + area, not the
// donut's polar geometry: this is a single series over time, nothing to subdivide into slices.
export default function PriceHistoryChart({ points, accentColor }: PriceHistoryChartProps) {
  const lineRef = useRef<SVGPathElement>(null);

  const amounts = points.map((point) => point.amount);
  const min = Math.min(...amounts);
  const max = Math.max(...amounts);
  const range = max - min || 1;
  const lastIndex = Math.max(points.length - 1, 1);

  function xFor(index: number) {
    return PADDING + (index / lastIndex) * (WIDTH - PADDING * 2);
  }
  function yFor(amount: number) {
    return HEIGHT - PADDING - ((amount - min) / range) * (HEIGHT - PADDING * 2);
  }

  const linePath = points.map((point, i) => `${i === 0 ? "M" : "L"} ${xFor(i)} ${yFor(point.amount)}`).join(" ");
  const areaPath = `${linePath} L ${xFor(points.length - 1)} ${HEIGHT - PADDING} L ${xFor(0)} ${HEIGHT - PADDING} Z`;

  useEffect(() => {
    const line = lineRef.current;
    if (!line || points.length < 2) return;
    const length = line.getTotalLength();

    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      gsap.set(line, { strokeDashoffset: 0 });
      return;
    }

    gsap.set(line, { strokeDasharray: length, strokeDashoffset: length });
    const tween = gsap.to(line, { strokeDashoffset: 0, duration: 1, ease: "power2.out" });
    return () => {
      tween.kill();
    };
  }, [points]);

  return (
    <svg viewBox={`0 0 ${WIDTH} ${HEIGHT}`} className={styles.chart} role="img" aria-label="Historial de precio">
      <path d={areaPath} fill={withOpacity(accentColor, 0.18)} stroke="none" />
      <path ref={lineRef} d={linePath} fill="none" stroke={accentColor} strokeWidth={2} strokeLinejoin="round" strokeLinecap="round" />
      {points.map((point, i) => (
        <circle
          key={point.date}
          cx={xFor(i)}
          cy={yFor(point.amount)}
          r={3}
          className={styles.dot}
          stroke={accentColor}
          strokeWidth={2}
        />
      ))}
    </svg>
  );
}

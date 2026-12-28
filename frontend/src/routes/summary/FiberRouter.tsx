// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { CSSProperties } from "react";

import { ROUTER_SKIN } from "../../lib/cardSkins";
import styles from "./FiberRouter.module.css";

const { cable, connector, router, wifi, pulses, leds } = ROUTER_SKIN;

// §5.2 — three 90°-arc paths centered on (cx, cy), one per radius, each a `quarter turn` ending
// just above/right of the point directly above center (so the arcs read as "signal going up and
// out", matching DialTicks/PowerLines' own precomputed-geometry convention).
function wifiArcPath(cx: number, cy: number, r: number) {
  const a1 = ((225 * Math.PI) / 180) as number;
  const a2 = ((315 * Math.PI) / 180) as number;
  const x1 = cx + r * Math.cos(a1);
  const y1 = cy + r * Math.sin(a1);
  const x2 = cx + r * Math.cos(a2);
  const y2 = cy + r * Math.sin(a2);
  return `M${x1.toFixed(1)} ${y1.toFixed(1)} A ${r} ${r} 0 0 1 ${x2.toFixed(1)} ${y2.toFixed(1)}`;
}

// lib/cardSkins.ts § ROUTER_SKIN — Fibra y móvil's fiber cable, connector, router and wifi
// arcs. Destellos (the pulses riding the cable) use the same `offset-path` technique as
// PowerLines' amber pulses, but `offset-rotate: auto` instead of a fixed angle, since this
// cable's own curve means the pulse's elongated shape has to keep turning with it.
export default function FiberRouter() {
  return (
    <>
      <svg width={410} height={256} viewBox="0 0 410 256" fill="none" className={styles.svg} aria-hidden="true">
        <path d={cable.d} stroke={cable.color} strokeWidth={cable.width} strokeLinecap="round" />
        <path d={cable.d} stroke={cable.shine} strokeWidth={1} strokeLinecap="round" transform="translate(0,-1)" />
        <path
          d={`M${connector.x - 13} ${connector.y + 3} L${connector.x + 1} ${connector.y + 1.5} L${connector.x + 1} ${connector.y + 12.5} L${connector.x - 13} ${connector.y + 11} Z`}
          fill={connector.boot}
        />
        <rect x={connector.x} y={connector.y} width={connector.w} height={connector.h} rx={2} fill={connector.color} />
        <path
          d={`M${connector.x + 4} ${connector.y} V${connector.y + connector.h} M${connector.x + 8} ${connector.y} V${connector.y + connector.h} M${connector.x + 12} ${connector.y} V${connector.y + connector.h}`}
          stroke="rgba(0,0,0,0.22)"
          strokeWidth={1}
        />
        <rect x={connector.x} y={connector.y} width={connector.w} height={3} rx={1.5} fill="rgba(255,255,255,0.3)" />
      </svg>

      <svg
        width={410}
        height={256}
        viewBox="0 0 410 256"
        fill="none"
        stroke={wifi.color}
        strokeWidth={wifi.width}
        strokeLinecap="round"
        className={styles.svg}
        aria-hidden="true"
        style={{ overflow: "visible" }}
      >
        {wifi.radii.map((r, i) => (
          <path
            key={r}
            className={styles.wifiArc}
            d={wifiArcPath(wifi.cx, wifi.cy, r)}
            style={{ animationDuration: `${wifi.seconds}s`, animationDelay: `${i * wifi.step}s` }}
          />
        ))}
      </svg>

      <div
        className={styles.router}
        aria-hidden="true"
        style={{ left: router.left, top: router.top, width: router.width, height: router.height, background: router.body }}
      >
        <div className={styles.routerBoca} />
        <div className={styles.routerPanel} style={{ background: router.panel }}>
          {leds.map((led, i) => (
            <div key={led.label} className={styles.ledColumn} style={{ left: 8 + i * 33 }}>
              <div
                className={led.kind === "hit" ? `${styles.led} ${styles.ledHit}` : `${styles.led} ${styles.ledTraffic}`}
                style={
                  {
                    background: router.led,
                    boxShadow: `0 0 6px ${router.ledGlow}`,
                    ...(led.kind === "traffic"
                      ? { animationDuration: `${led.seconds}s`, animationDelay: `${led.delay}s` }
                      : {}),
                  } as CSSProperties
                }
              />
              <span className={led.kind === "hit" ? styles.ledLabelHit : styles.ledLabel}>{led.label}</span>
            </div>
          ))}
        </div>
      </div>
      {router.feet.map((left) => (
        <div key={left} className={styles.pata} style={{ left }} />
      ))}

      {Array.from({ length: pulses.count }, (_, i) => (
        <div
          key={i}
          className={styles.destello}
          aria-hidden="true"
          style={
            {
              boxShadow: `0 0 7px 2px ${pulses.glow}`,
              offsetPath: `path('${cable.d}')`,
              animationDuration: `${pulses.seconds}s`,
              animationDelay: `${-(i * pulses.seconds) / pulses.count}s`,
            } as CSSProperties
          }
        />
      ))}
    </>
  );
}

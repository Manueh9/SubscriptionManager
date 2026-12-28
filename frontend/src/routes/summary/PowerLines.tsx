// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { CSSProperties } from "react";

import { TORRES_SKIN } from "../../lib/cardSkins";
import styles from "./PowerLines.module.css";

const f = (n: number) => n.toFixed(1);

// §5.3 — a lattice pylon: two legs meeting at a point, five X-braced sections, two cross-arms
// with their own stay wires, and an insulator hanging from each arm tip (where the cables
// attach). Returns the tower's own `d` plus the four insulator tips, in card-SVG coordinates.
function towerPath(x: number, base: number, h: number) {
  const top = base - h;
  const w0 = 0.2 * h;
  const wt = 0.05 * h;
  const neck = top + 0.12 * h;
  const y1 = top + 0.18 * h;
  const L1 = 0.34 * h;
  const y2 = top + 0.36 * h;
  const L2 = 0.26 * h;
  const ins = 0.06 * h;
  const d: string[] = [];

  d.push(`M${f(x - w0)} ${base} L${f(x - wt)} ${f(neck)} L${f(x)} ${f(top)} L${f(x + wt)} ${f(neck)} L${f(x + w0)} ${base}`);

  const lv = Array.from({ length: 6 }, (_, i) => {
    const t = i / 5;
    return { y: base - t * (base - neck), hw: w0 - t * (w0 - wt) };
  });
  for (let i = 0; i < 5; i++) {
    const a = lv[i];
    const b = lv[i + 1];
    d.push(
      `M${f(x - a.hw)} ${f(a.y)} L${f(x + b.hw)} ${f(b.y)} M${f(x + a.hw)} ${f(a.y)} L${f(x - b.hw)} ${f(b.y)} M${f(x - b.hw)} ${f(b.y)} L${f(x + b.hw)} ${f(b.y)}`,
    );
  }

  d.push(
    `M${f(x - L1)} ${f(y1)} L${f(x + L1)} ${f(y1)} M${f(x - L1)} ${f(y1)} L${f(x - wt)} ${f(y1 - 0.06 * h)} M${f(x + L1)} ${f(y1)} L${f(x + wt)} ${f(y1 - 0.06 * h)}`,
  );
  d.push(
    `M${f(x - L2)} ${f(y2)} L${f(x + L2)} ${f(y2)} M${f(x - L2)} ${f(y2)} L${f(x - wt * 1.6)} ${f(y2 - 0.05 * h)} M${f(x + L2)} ${f(y2)} L${f(x + wt * 1.6)} ${f(y2 - 0.05 * h)}`,
  );

  const tips = ([
    [x - L1, y1],
    [x + L1, y1],
    [x - L2, y2],
    [x + L2, y2],
  ] as const).map(([tx, ty]) => {
    d.push(`M${f(tx)} ${f(ty)} L${f(tx)} ${f(ty + ins)}`);
    return [tx, ty + ins] as const;
  });

  return { d: d.join(" "), tips };
}

// §5.4 — a cable hanging in three catenary-ish arcs: from the left edge to the first pylon,
// from there to the second (sagging a bit below whichever tip is lower), then to the right edge.
function cablePath(a: readonly [number, number], b: readonly [number, number]) {
  const [ax, ay] = a;
  const [bx, by] = b;
  return (
    `M-10 ${f(ay + 12)} Q ${f((ax - 10) / 2)} ${f(ay + 22)} ${f(ax)} ${f(ay)} ` +
    `Q ${f((ax + bx) / 2)} ${f(Math.max(ay, by) + 16)} ${f(bx)} ${f(by)} ` +
    `Q ${f((bx + 420) / 2)} ${f(by + 14)} 420 ${f(by + 8)}`
  );
}

// Computed once at module load — the geometry is fixed (§10's own note), never per-render.
const [bigTowerSpec, smallTowerSpec] = TORRES_SKIN.towers;
const bigTower = towerPath(bigTowerSpec.x, bigTowerSpec.base, bigTowerSpec.h);
const smallTower = towerPath(smallTowerSpec.x, smallTowerSpec.base, smallTowerSpec.h);
const cablePaths = bigTower.tips.map((tip, i) => cablePath(tip, smallTower.tips[i]));

interface PowerLinesProps {
  /** Front face only (§7: the back drops the pylons/cables/pulses — just sky, stars, ground). */
  towers?: boolean;
}

export default function PowerLines({ towers = true }: PowerLinesProps) {
  return (
    <>
      <svg width={410} height={256} viewBox="0 0 410 256" fill="none" className={styles.svg} aria-hidden="true">
        {TORRES_SKIN.stars.map((star, i) => (
          <circle key={i} cx={star.cx} cy={star.cy} r={star.r} fill="#FFFFFF" opacity={star.o} />
        ))}
        <path d={TORRES_SKIN.ground.d} fill={TORRES_SKIN.ground.fill} />
        {towers && (
          <>
            {cablePaths.map((d, i) => (
              <path key={i} d={d} stroke={TORRES_SKIN.cable.color} strokeWidth={TORRES_SKIN.cable.width} fill="none" />
            ))}
            <path
              d={bigTower.d}
              stroke={TORRES_SKIN.towerColor}
              strokeWidth={bigTowerSpec.stroke}
              fill="none"
              strokeLinecap="round"
              strokeLinejoin="round"
            />
            <path
              d={smallTower.d}
              stroke={TORRES_SKIN.towerColor}
              strokeWidth={smallTowerSpec.stroke}
              fill="none"
              strokeLinecap="round"
              strokeLinejoin="round"
            />
          </>
        )}
      </svg>
      {towers &&
        TORRES_SKIN.pulses.map((pulse, i) => (
          <div
            key={i}
            className={styles.pulse}
            aria-hidden="true"
            style={
              {
                width: TORRES_SKIN.pulse.size,
                height: TORRES_SKIN.pulse.size,
                background: TORRES_SKIN.pulse.color,
                boxShadow: TORRES_SKIN.pulse.glow,
                offsetPath: `path('${cablePaths[pulse.cable]}')`,
                animationDuration: `${pulse.duration}s`,
                animationDelay: `${pulse.delay}s`,
              } as CSSProperties
            }
          />
        ))}
    </>
  );
}

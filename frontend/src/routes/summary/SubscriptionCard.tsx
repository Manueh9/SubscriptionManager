// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useRef } from "react";
import type { CSSProperties, KeyboardEvent, MouseEvent } from "react";
import gsap from "gsap";
import { Link } from "react-router";

import type { RecurringExpense } from "../../api/types";
import { cardBackgroundLayers } from "../../lib/cardBackground";
import { chargesPerYearDetail, cycleLabel, isAnnualCycle } from "../../lib/cycle";
import { EASE_CARD_FLIP } from "../../lib/easing";
import { withOpacity } from "../../lib/engraving";
import { formatCurrency, formatShortDate } from "../../lib/format";
import { kindLabel } from "../../lib/kind";
import ServiceIcon, { type IconName } from "../../lib/icons";
import { cardBadge } from "../../lib/upcomingEvents";
import styles from "./SubscriptionCard.module.css";
import DaysRing from "./DaysRing";

interface SubscriptionCardProps {
  expense: RecurringExpense;
  flipped: boolean;
  staggerDelay: number;
  onToggleFlip: (id: number) => void;
  /** Spec § 5: "la navegación al detalle... debe ir por otro control" — a link on the back
   * face. Off by default (Detail.tsx reuses this same card to show the very page it would
   * link to), on when the wallet renders it. */
  showDetailLink?: boolean;
}

// Dashboard.es.md § 4.7, adapted per spec 12.3 (kind instead of category, real cycleProgress
// instead of fixed 30/365, chargesPerYear on the back, event badges). Three nested layers, per
// § 8's note that entrance/tilt/flip must stay on separate transforms so they don't fight each
// other: .outer (perspective) > .tilt (hover tilt, written directly to the DOM) > .inner
// (preserve-3d, the 180° flip, driven by GSAP).
export default function SubscriptionCard({
  expense,
  flipped,
  staggerDelay,
  onToggleFlip,
  showDetailLink = false,
}: SubscriptionCardProps) {
  const tiltRef = useRef<HTMLDivElement>(null);
  const innerRef = useRef<HTMLDivElement>(null);
  const justClickedRef = useRef(false);

  useEffect(() => {
    const inner = innerRef.current;
    if (!inner) return;

    const targetRotation = flipped ? 180 : 0;
    const delay = justClickedRef.current ? 0 : staggerDelay;
    justClickedRef.current = false;

    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      gsap.set(inner, { rotateY: targetRotation });
      return;
    }

    const tween = gsap.to(inner, { rotateY: targetRotation, duration: 0.85, delay, ease: EASE_CARD_FLIP });
    return () => {
      tween.kill();
    };
  }, [flipped, staggerDelay]);

  function handleMouseMove(event: MouseEvent<HTMLDivElement>) {
    const el = tiltRef.current;
    if (!el || window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    const rect = event.currentTarget.getBoundingClientRect();
    const px = (event.clientX - rect.left) / rect.width;
    const py = (event.clientY - rect.top) / rect.height;
    const rotateY = (px - 0.5) * 2 * 6.5;
    const rotateX = (0.5 - py) * 2 * 4.5;
    el.style.transform = `translateY(-6px) rotateX(${rotateX}deg) rotateY(${rotateY}deg)`;
    el.style.setProperty("--mx", `${px * 100}%`);
    el.style.setProperty("--my", `${py * 100}%`);
  }

  function handleMouseLeave() {
    const el = tiltRef.current;
    if (el) el.style.transform = "";
  }

  function handleClick() {
    justClickedRef.current = true;
    onToggleFlip(expense.id);
  }

  // § 5 accessibility: "Enter/Espacio gira". A plain <div role="button"> instead of a real
  // <button> — the back face's "Ver detalle" link (below) is interactive content, which HTML
  // forbids nesting inside a real <button>.
  function handleKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    if (event.key === "Enter" || event.key === " ") {
      event.preventDefault();
      handleClick();
    }
  }

  const isAnnual = isAnnualCycle(expense.intervalUnit);
  const cycle = cycleLabel(expense);
  const badge = cardBadge(expense.upcomingEvents);
  const iconName = expense.icon as IconName;
  const backgroundImage = cardBackgroundLayers(expense.kind, expense.accentColor);
  const annualBorderColor = withOpacity(expense.accentColor, 0.9);
  const frameColor = withOpacity(expense.accentColor, 0.22);
  const rosetteBackground = `repeating-conic-gradient(${withOpacity(expense.accentColor, 0.35)} 0deg 3deg, transparent 3deg 15deg)`;

  const faceVars = { "--card-border-annual": annualBorderColor, "--card-frame-color": frameColor } as CSSProperties;

  return (
    <div
      role="button"
      tabIndex={0}
      className={styles.outer}
      aria-pressed={flipped}
      aria-label={`${expense.name}, ${formatCurrency(expense.monthlyEquivalent, { estimate: expense.isEstimate })} al mes, próximo cobro ${expense.nextChargeDate ? formatShortDate(expense.nextChargeDate) : "sin fecha"}`}
      onClick={handleClick}
      onKeyDown={handleKeyDown}
      onMouseMove={handleMouseMove}
      onMouseLeave={handleMouseLeave}
    >
      <div ref={tiltRef} className={styles.tilt}>
        <div ref={innerRef} className={styles.inner}>
          <div
            className={`${styles.face} ${isAnnual ? styles.frontAnnual : styles.front}`}
            style={{ ...faceVars, backgroundImage }}
          >
            <div className={styles.innerFrame} />
            <div className={styles.glow} />
            <div className={styles.topRow}>
              <span className={styles.kindLabel}>{kindLabel(expense.kind)}</span>
              <span className={styles.cycleLabel}>{cycle}</span>
            </div>
            {badge && (
              <div className={styles.badgeRow}>
                <span className={styles.badge}>{badge}</span>
              </div>
            )}
            <div className={styles.middleRow}>
              <div className={styles.rosette} style={{ backgroundImage: rosetteBackground }} />
              <DaysRing
                progress={expense.cycleProgress ?? 0.04}
                days={expense.daysUntilNextCharge ?? 0}
                accentColor={expense.accentColor}
              />
            </div>
            <div className={styles.bottomRow}>
              <div className={styles.bottomLeft}>
                <span className={styles.iconBadge} style={{ color: expense.accentColor }}>
                  <ServiceIcon name={iconName} />
                </span>
                <div className={styles.nameDate}>
                  <p className={styles.name}>{expense.name}</p>
                  <p className={styles.date}>
                    {expense.nextChargeDate ? formatShortDate(expense.nextChargeDate) : "sin fecha"}
                  </p>
                </div>
              </div>
              <div className={styles.priceBlock}>
                <p className={`${styles.price} tabular-nums`}>
                  {formatCurrency(expense.monthlyEquivalent, { estimate: expense.isEstimate })}
                </p>
                <p className={styles.priceCaption}>
                  {isAnnual
                    ? `AL MES · ${formatCurrency(expense.annualCost, { estimate: expense.isEstimate })}/AÑO`
                    : "AL MES"}
                </p>
              </div>
            </div>
          </div>

          <div
            className={`${styles.face} ${isAnnual ? styles.backAnnual : styles.back}`}
            style={{ ...faceVars, backgroundImage }}
          >
            <div className={styles.innerFrame} />
            <div className={styles.backBand} />
            <div className={styles.backTop}>
              <div>
                <span className={styles.kindLabel}>Coste anual</span>
                <p className={styles.backDetail}>{chargesPerYearDetail(expense)}</p>
              </div>
              <p className={`${styles.backMultiplier} tabular-nums`}>×{expense.chargesPerYear}</p>
            </div>
            <div className={styles.middleRow} />
            <div className={styles.bottomRow}>
              <div className={styles.bottomLeft}>
                <span className={styles.iconBadge} style={{ color: expense.accentColor }}>
                  <ServiceIcon name={iconName} />
                </span>
                <div className={styles.nameDate}>
                  <p className={styles.name}>{expense.name}</p>
                  <p className={styles.date}>cobro {cycle}</p>
                </div>
              </div>
              <div className={styles.priceBlock}>
                <p className={`${styles.price} tabular-nums`}>
                  {formatCurrency(expense.annualCost, { estimate: expense.isEstimate })}
                </p>
                <p className={styles.priceCaption}>AL AÑO</p>
              </div>
            </div>
            {showDetailLink && (
              <Link
                to={`/expenses/${expense.id}`}
                className={styles.detailLink}
                onClick={(event) => event.stopPropagation()}
              >
                Ver detalle
              </Link>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}

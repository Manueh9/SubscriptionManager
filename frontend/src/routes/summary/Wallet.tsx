// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useRef, useState } from "react";
import gsap from "gsap";

import type { RecurringExpense } from "../../api/types";
import type { Period } from "../../components/PeriodToggle";
import { EASE_WALLET_HOVER } from "../../lib/easing";
import styles from "./Wallet.module.css";
import SubscriptionCard from "./SubscriptionCard";

const CARD_HEIGHT = 256;
const STACK_OFFSET = 60;
const PEEK_EXTRA = 150;

interface WalletProps {
  expenses: RecurringExpense[];
  period: Period;
}

// Dashboard.es.md § 4.6: a stack of cards, one per active expense (already ordered by
// nextChargeDate — Api.es.md), each showing a 60px strip until hovered.
export default function Wallet({ expenses, period }: WalletProps) {
  const [clickedIds, setClickedIds] = useState<Set<number>>(new Set());
  const [hoveredIndex, setHoveredIndex] = useState<number | null>(null);
  const slotRefs = useRef<(HTMLDivElement | null)[]>([]);
  const containerRef = useRef<HTMLDivElement>(null);

  // Spec § 5: changing the period cancels every individual flip override — all cards end up
  // showing the same face (the one matching the new period) once this clears. Adjusting state
  // during render (react.dev's own pattern for "reset state when a prop changes") instead of
  // an effect — an effect here would commit one extra render before the reset took effect.
  const [previousPeriod, setPreviousPeriod] = useState(period);
  if (period !== previousPeriod) {
    setPreviousPeriod(period);
    setClickedIds(new Set());
  }

  const baseHeight = CARD_HEIGHT + Math.max(0, expenses.length - 1) * STACK_OFFSET;

  // § 4.6 hover: a card that isn't the first pushes itself and everything below it down
  // 150px more so it can peek out almost entirely; the container grows to match.
  useEffect(() => {
    const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    const targetHeight = hoveredIndex !== null && hoveredIndex > 0 ? baseHeight + PEEK_EXTRA : baseHeight;

    slotRefs.current.forEach((slot, i) => {
      if (!slot) return;
      const shouldPeek = hoveredIndex !== null && hoveredIndex > 0 && i >= hoveredIndex;
      const targetY = shouldPeek ? PEEK_EXTRA : 0;
      if (reducedMotion) {
        gsap.set(slot, { y: targetY });
      } else {
        gsap.to(slot, { y: targetY, duration: 0.65, ease: EASE_WALLET_HOVER });
      }
    });

    const container = containerRef.current;
    if (container) {
      if (reducedMotion) {
        gsap.set(container, { height: targetHeight });
      } else {
        gsap.to(container, { height: targetHeight, duration: 0.65, ease: EASE_WALLET_HOVER });
      }
    }
  }, [hoveredIndex, baseHeight]);

  // § 5 "Carga": cards deal in from the bottom-right with a bounce, starting with the back of
  // the stack (highest index) and cascading up to the front card.
  useEffect(() => {
    const slots = slotRefs.current.filter((slot): slot is HTMLDivElement => slot !== null);
    if (slots.length === 0 || window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;

    const timeline = gsap.from(slots, {
      x: 150,
      y: 80,
      rotate: 10,
      opacity: 0,
      duration: 0.9,
      ease: "back.out(1.4)",
      stagger: { each: 0.08, from: "end" },
    });
    return () => {
      // .revert() (not .kill()) — React StrictMode's double effect invocation on mount would
      // otherwise kill the tween mid-flight and leave the opacity:0/translated inline styles
      // it already applied in place, so the re-run's `.from()` reads those as its own target
      // and the cards stay stuck invisible forever.
      timeline.revert();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [expenses.length]);

  function handleToggleFlip(id: number) {
    setClickedIds((previous) => {
      const next = new Set(previous);
      if (next.has(id)) {
        next.delete(id);
      } else {
        next.add(id);
      }
      return next;
    });
  }

  const hasEstimates = expenses.some((expense) => expense.isEstimate);

  return (
    <div className={styles.wrapper}>
      <div className={styles.header}>
        <p className={styles.title}>Tu cartera</p>
        <p className={styles.hint}>pulsa una tarjeta para darle la vuelta</p>
      </div>
      {hasEstimates && <p className={styles.estimateNote}>Los importes variables son estimados.</p>}
      {expenses.length === 0 ? (
        <p className={styles.empty}>Todavía no tienes ningún gasto activo.</p>
      ) : (
        <div ref={containerRef} className={styles.stack} style={{ height: baseHeight }} onMouseLeave={() => setHoveredIndex(null)}>
          {expenses.map((expense, index) => (
            <div
              key={expense.id}
              ref={(el) => {
                slotRefs.current[index] = el;
              }}
              className={styles.slot}
              style={{ top: index * STACK_OFFSET, zIndex: expenses.length - index }}
              onMouseEnter={() => setHoveredIndex(index)}
            >
              <SubscriptionCard
                expense={expense}
                flipped={(period === "year") !== clickedIds.has(expense.id)}
                staggerDelay={(period === "year" ? index : expenses.length - 1 - index) * 0.06}
                onToggleFlip={handleToggleFlip}
                showDetailLink
              />
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useRef } from "react";
import gsap from "gsap";

import { formatAmount } from "../lib/format";

interface AnimatedAmountProps {
  value: number;
  duration?: number;
}

// Dashboard.es.md § 4.3: counts up from the previous value to the new one (0 on first mount)
// over `duration`. Writes straight to the DOM in `onUpdate` instead of React state — a 1.1s
// tween fires dozens of updates, and state would re-render the whole subtree on every one
// (§ 8's performance note: animate only transform/opacity from React's point of view, drive
// anything per-frame through a ref). `prefers-reduced-motion` skips the tween entirely (§ 5
// accessibility: "sin contadores... valores finales directos").
export default function AnimatedAmount({ value, duration = 1.1 }: AnimatedAmountProps) {
  const elRef = useRef<HTMLSpanElement | null>(null);
  const previousValue = useRef(0);

  // A callback ref, not a JSX child: the span never has React-rendered text, so React's
  // reconciler never fights the direct textContent writes below (its vdom has nothing to
  // reconcile against). This also sets the very first frame synchronously at commit time,
  // before paint — no flash of empty content while waiting for the effect below to run.
  const setRef = (el: HTMLSpanElement | null) => {
    elRef.current = el;
    if (el && !el.textContent) {
      el.textContent = formatAmount(previousValue.current);
    }
  };

  useEffect(() => {
    const el = elRef.current;
    if (!el) return;

    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      el.textContent = formatAmount(value);
      previousValue.current = value;
      return;
    }

    const counter = { amount: previousValue.current };
    const tween = gsap.to(counter, {
      amount: value,
      duration,
      ease: "power3.inOut",
      onUpdate: () => {
        el.textContent = formatAmount(counter.amount);
      },
      onComplete: () => {
        previousValue.current = value;
      },
    });

    return () => {
      tween.kill();
    };
  }, [value, duration]);

  return <span ref={setRef} className="tabular-nums" />;
}

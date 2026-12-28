// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useRef } from "react";
import type { CSSProperties, KeyboardEvent, MouseEvent } from "react";
import gsap from "gsap";
import { Link } from "react-router";

import type { RecurringExpense } from "../../api/types";
import { cardBackgroundLayers } from "../../lib/cardBackground";
import {
  ALMACENAMIENTO_SKIN,
  AURICULARES_SKIN,
  CAJA_SKIN,
  CIELO_SKIN,
  getCardSkin,
  MINIATURAS_SKIN,
  MOSAICO_SKIN,
  MULTIDEPORTE_SKIN,
  MURO_SKIN,
  NOCHE_SKIN,
  ROUTER_SKIN,
  TELEVISOR_SKIN,
  TELON_SKIN,
  TORRES_SKIN,
  VENTANAS_SKIN,
  VINILO_SKIN,
} from "../../lib/cardSkins";
import { chargesPerYearDetail, cycleLabel, isAnnualCycle } from "../../lib/cycle";
import { withOpacity } from "../../lib/engraving";
import { formatCurrency, formatShortDate } from "../../lib/format";
import { kindLabel } from "../../lib/kind";
import ServiceIcon, { type IconName } from "../../lib/icons";
import { cardBadge } from "../../lib/upcomingEvents";
import styles from "./SubscriptionCard.module.css";
import ChannelMosaic from "./ChannelMosaic";
import DaysRing from "./DaysRing";
import DialTicks from "./DialTicks";
import DriftingCloud from "./DriftingCloud";
import FiberRouter from "./FiberRouter";
import Headphones from "./Headphones";
import NightSky from "./NightSky";
import PackingTape from "./PackingTape";
import PosterWall from "./PosterWall";
import PowerLines from "./PowerLines";
import ShippingLabel from "./ShippingLabel";
import SportsCycle from "./SportsCycle";
import StorageBar from "./StorageBar";
import ThumbFeed from "./ThumbFeed";
import TvScreen from "./TvScreen";
import VinylDisc from "./VinylDisc";
import WindowCascade from "./WindowCascade";

// lib/cardSkins.ts § CIELO_SKIN.clouds — three drifting clouds, back to front, identical on
// both faces, so this is shared instead of repeating the `.map` twice.
function CloudField() {
  return (
    <>
      {CIELO_SKIN.clouds.map((c, i) => (
        <DriftingCloud
          key={i}
          w={c.w}
          left={c.left}
          top={c.top}
          opacity={c.opacity}
          duration={c.duration}
          delay={c.delay}
          shadow={CIELO_SKIN.cloudShadow}
          driftPx={CIELO_SKIN.driftPx}
        />
      ))}
    </>
  );
}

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
  const hasShownAFaceRef = useRef(false);

  // Verified live, against a real browser, with a real mouse (not just a synthetic click): a
  // true 3D `rotateY` flip on `.inner` is not reliable here. On its own, its content stops
  // painting once the rotation passes roughly ±90° — and even kept inside that window, the
  // card's *own* mouse-tilt effect below (`.tilt`'s independent rotateX/rotateY, written on
  // every `mousemove`) composes with it unpredictably and can blank the card anyway, since a
  // real user's cursor is essentially never sitting dead-center when they click. Rather than
  // chase a 3D interaction this engine won't render consistently, the flip is done in 2D:
  // `.inner` is squeezed to `scaleX(0)` (the card's edge, same moment a real flip would be
  // edge-on anyway), the face is swapped via `visibility` right there, and it unsqueezes back
  // to `scaleX(1)` showing the new face. `.tilt`'s hover tilt is untouched by this — different
  // transform properties on different elements, nothing left for them to fight over.
  function showFace(inner: HTMLDivElement, showBack: boolean) {
    const front = inner.children[0] as HTMLElement | undefined;
    const back = inner.children[1] as HTMLElement | undefined;
    if (front) front.style.visibility = showBack ? "hidden" : "visible";
    if (back) back.style.visibility = showBack ? "visible" : "hidden";
  }

  useEffect(() => {
    const inner = innerRef.current;
    if (!inner) return;

    const delay = justClickedRef.current ? 0 : staggerDelay;
    justClickedRef.current = false;

    if (!hasShownAFaceRef.current) {
      // First render for this card — nothing to turn through, just show the right one at rest.
      hasShownAFaceRef.current = true;
      showFace(inner, flipped);
      gsap.set(inner, { scaleX: 1, rotateY: 0 });
      return;
    }

    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      showFace(inner, flipped);
      return;
    }

    // One single continuous tween, not two stitched together — stitching two eased `.to()`
    // calls (the previous approach) means each one decelerates to a stop and the next
    // re-accelerates from rest, which reads as a visible pause right at the turn. Driving a
    // plain 0→π "angle" with one ease instead, and deriving scaleX/rotateY from it every
    // frame, never lets the motion's velocity hit zero mid-flip: `scaleX = |cos(angle)|` is
    // exactly the apparent width of a flat card rotating at a steady rate (so it reads as
    // genuinely turning, not just squeezing), and `rotateY = turnAngle · sin(angle)` adds the
    // same small, safe tilt (±25°, nowhere near the ~90° danger zone, even stacked with
    // `.tilt`'s own ±6.5° hover tilt) without ever stopping to swap signs.
    const duration = 0.6;
    const turnAngle = 25;
    const state = { t: 0 };
    let faceSwapped = false;
    const tween = gsap.to(state, {
      t: 1,
      duration,
      delay,
      ease: "power2.inOut",
      onUpdate: () => {
        const angle = state.t * Math.PI;
        gsap.set(inner, { scaleX: Math.abs(Math.cos(angle)), rotateY: turnAngle * Math.sin(angle) });
        if (!faceSwapped && state.t >= 0.5) {
          faceSwapped = true;
          showFace(inner, flipped);
        }
      },
    });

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
  // lib/cardSkins.ts: a catalogId can replace the whole default look with its own ("telón" for
  // Netflix) — decided purely in the frontend, never stored in the database.
  const skin = getCardSkin(expense.catalogId);
  const isTelon = skin === "telon";
  const isVinilo = skin === "vinilo";
  const isNoche = skin === "noche";
  const isCielo = skin === "cielo";
  const isTelevisor = skin === "televisor";
  const isMiniaturas = skin === "miniaturas";
  const isMultideporte = skin === "multideporte";
  const isCaja = skin === "caja";
  const isAlmacenamiento = skin === "almacenamiento";
  const isMuro = skin === "muro";
  const isMosaico = skin === "mosaico";
  const isAuriculares = skin === "auriculares";
  const isVentanas = skin === "ventanas";
  const isTorres = skin === "torres";
  const isRouter = skin === "router";
  const isSkinned =
    isTelon ||
    isVinilo ||
    isNoche ||
    isCielo ||
    isTelevisor ||
    isMiniaturas ||
    isMultideporte ||
    isCaja ||
    isAlmacenamiento ||
    isMuro ||
    isMosaico ||
    isAuriculares ||
    isVentanas ||
    isTorres ||
    isRouter;
  const backgroundImage = isTelon
    ? TELON_SKIN.front
    : isVinilo
      ? VINILO_SKIN.front
      : isNoche
        ? NOCHE_SKIN.front
        : isCielo
          ? CIELO_SKIN.front
          : isTelevisor
            ? TELEVISOR_SKIN.front
            : isMiniaturas
              ? MINIATURAS_SKIN.front
              : isMultideporte
                ? MULTIDEPORTE_SKIN.front
                : isCaja
                  ? CAJA_SKIN.front
                  : isAlmacenamiento
                    ? ALMACENAMIENTO_SKIN.front
                    : isMuro
                      ? MURO_SKIN.front
                      : isMosaico
                        ? MOSAICO_SKIN.front
                        : isAuriculares
                          ? AURICULARES_SKIN.front
                          : isVentanas
                            ? VENTANAS_SKIN.front
                            : isTorres
                              ? TORRES_SKIN.front
                              : isRouter
                                ? ROUTER_SKIN.front
                                : cardBackgroundLayers(expense.kind, expense.accentColor);
  const backBackgroundImage = isTelon
    ? `${TELON_SKIN.backOverlay}, ${TELON_SKIN.front}`
    : isVinilo
      ? `${VINILO_SKIN.backOverlay}, ${VINILO_SKIN.front}`
      : isNoche
        ? `${NOCHE_SKIN.backOverlay}, ${NOCHE_SKIN.front}`
        : isCielo
          ? `${CIELO_SKIN.backOverlay}, ${CIELO_SKIN.front}`
          : isTelevisor
            ? `${TELEVISOR_SKIN.backOverlay}, ${TELEVISOR_SKIN.front}`
            : isMiniaturas
              ? `${MINIATURAS_SKIN.backOverlay}, ${MINIATURAS_SKIN.front}`
              : isMultideporte
                ? `${MULTIDEPORTE_SKIN.backOverlay}, ${MULTIDEPORTE_SKIN.front}`
                : isCaja
                  ? `${CAJA_SKIN.backOverlay}, ${CAJA_SKIN.front}`
                  : isAlmacenamiento
                    ? `${ALMACENAMIENTO_SKIN.backOverlay}, ${ALMACENAMIENTO_SKIN.front}`
                    : isMuro
                      ? `${MURO_SKIN.backOverlay}, ${MURO_SKIN.front}`
                      : isMosaico
                        ? `${MOSAICO_SKIN.backOverlay}, ${MOSAICO_SKIN.front}`
                        : isAuriculares
                          ? `${AURICULARES_SKIN.backOverlay}, ${AURICULARES_SKIN.front}`
                          : isVentanas
                            ? `${VENTANAS_SKIN.backOverlay}, ${VENTANAS_SKIN.front}`
                            : isTorres
                              ? `${TORRES_SKIN.backOverlay}, ${TORRES_SKIN.front}`
                              : isRouter
                                ? `${ROUTER_SKIN.backOverlay}, ${ROUTER_SKIN.front}`
                                : backgroundImage;
  const iconColor = isTelon
    ? TELON_SKIN.iconColor
    : isVinilo
      ? VINILO_SKIN.iconColor
      : isNoche
        ? NOCHE_SKIN.iconColor
        : isCielo
          ? CIELO_SKIN.iconColor
          : isTelevisor
            ? TELEVISOR_SKIN.iconColor
            : isMiniaturas
              ? MINIATURAS_SKIN.iconColor
              : isMultideporte
                ? MULTIDEPORTE_SKIN.iconColor
                : isCaja
                  ? CAJA_SKIN.iconColor
                  : isAlmacenamiento
                    ? ALMACENAMIENTO_SKIN.iconColor
                    : isMuro
                      ? MURO_SKIN.iconColor
                      : isMosaico
                        ? MOSAICO_SKIN.iconColor
                        : isAuriculares
                          ? AURICULARES_SKIN.iconColor
                          : isVentanas
                            ? VENTANAS_SKIN.iconColor
                            : isTorres
                              ? TORRES_SKIN.iconColor
                              : isRouter
                                ? ROUTER_SKIN.iconColor
                                : expense.accentColor;
  const annualBorderColor = withOpacity(expense.accentColor, 0.9);
  const frameColor = withOpacity(expense.accentColor, 0.22);
  const rosetteBackground = `repeating-conic-gradient(${withOpacity(expense.accentColor, 0.35)} 0deg 3deg, transparent 3deg 15deg)`;

  // §10 of Caja's spec: dark-text colors live as skin data, applied as custom properties that
  // the shared `.skinFace` rules read (lib/cardSkins.ts § CAJA_SKIN) — every other skin leaves
  // these unset and keeps the white defaults, so this needs no `isCaja` branch in the CSS.
  const faceVars = {
    "--card-border-annual": annualBorderColor,
    "--card-frame-color": frameColor,
    ...(isCaja
      ? {
          "--skin-text": CAJA_SKIN.text,
          "--skin-text-muted": CAJA_SKIN.textMuted,
          "--skin-label": CAJA_SKIN.labelColor,
          "--skin-text-shadow": "none",
        }
      : {}),
  } as CSSProperties;

  const skinFaceExtra = isNoche
    ? styles.nocheFace
    : isCielo
      ? styles.cieloFace
      : isTelevisor
        ? styles.televisorFace
        : isMiniaturas
          ? styles.miniaturasFace
          : isMultideporte
            ? styles.multideporteFace
            : isCaja
              ? styles.cajaFace
              : isAlmacenamiento
                ? styles.almacenamientoFace
                : isVentanas
                  ? styles.ventanasFace
                  : isTorres
                    ? styles.torresFace
                    : isRouter
                      ? styles.routerFace
                      : "";
  const frontFaceClass = isSkinned
    ? `${styles.face} ${styles.skinFace} ${skinFaceExtra}`
    : `${styles.face} ${isAnnual ? styles.frontAnnual : styles.front}`;
  const backFaceClass = isSkinned
    ? `${styles.face} ${styles.skinFace} ${skinFaceExtra}`
    : `${styles.face} ${isAnnual ? styles.backAnnual : styles.back}`;

  return (
    <div
      role="button"
      tabIndex={0}
      className={styles.outer}
      aria-pressed={flipped}
      aria-label={`${expense.name}, ${expense.isEstimate ? "unos " : ""}${formatCurrency(expense.monthlyEquivalent)} al mes, próximo cobro ${expense.nextChargeDate ? formatShortDate(expense.nextChargeDate) : "sin fecha"}`}
      onClick={handleClick}
      onKeyDown={handleKeyDown}
      onMouseMove={handleMouseMove}
      onMouseLeave={handleMouseLeave}
    >
      <div ref={tiltRef} className={styles.tilt}>
        <div ref={innerRef} className={styles.inner}>
          <div className={frontFaceClass} style={{ ...faceVars, backgroundImage }}>
            {isTelon ? (
              <div className={styles.telonCenefa} aria-hidden="true" style={{ background: TELON_SKIN.cenefa }} />
            ) : isVinilo ? (
              <>
                <VinylDisc
                  size={VINILO_SKIN.disc.size}
                  left={VINILO_SKIN.disc.left}
                  top={VINILO_SKIN.disc.top}
                  background={VINILO_SKIN.disc.background}
                  shadow={VINILO_SKIN.disc.shadow}
                  secondsPerTurn={VINILO_SKIN.disc.secondsPerTurn}
                />
                <div className={styles.glow} />
              </>
            ) : isNoche ? (
              <>
                <NightSky />
                <div className={styles.glow} />
              </>
            ) : isCielo ? (
              <>
                <CloudField />
                <div className={styles.glow} />
              </>
            ) : isTelevisor ? (
              <>
                <TvScreen />
                <div className={styles.glow} />
              </>
            ) : isMiniaturas ? (
              <>
                <ThumbFeed />
                <div className={styles.glow} />
              </>
            ) : isMultideporte ? (
              <>
                <SportsCycle />
                <div className={styles.glow} />
              </>
            ) : isCaja ? (
              <>
                <PackingTape />
                <ShippingLabel />
                <div className={styles.skinVeil} style={{ background: CAJA_SKIN.vignette }} />
                <div className={styles.glow} />
              </>
            ) : isAlmacenamiento ? (
              <>
                <StorageBar />
                <div className={styles.skinVeil} style={{ background: ALMACENAMIENTO_SKIN.veil }} />
                <div className={styles.glow} />
              </>
            ) : isMuro ? (
              <>
                <PosterWall />
                <div className={styles.skinVeil} style={{ background: MURO_SKIN.sideVeil }} />
                <div className={styles.skinVeil} style={{ background: MURO_SKIN.edgeVeil }} />
                <div className={styles.glow} />
              </>
            ) : isMosaico ? (
              <>
                <ChannelMosaic />
                <div className={styles.skinVeil} style={{ background: MOSAICO_SKIN.veil }} />
                <div className={styles.glow} />
              </>
            ) : isAuriculares ? (
              <>
                <Headphones />
                <div className={styles.skinVeil} style={{ background: AURICULARES_SKIN.veil }} />
                <div className={styles.glow} />
              </>
            ) : isVentanas ? (
              <>
                <WindowCascade />
                <div className={styles.glow} />
              </>
            ) : isTorres ? (
              <>
                <PowerLines />
                <div className={styles.skinVeil} style={{ background: TORRES_SKIN.veil }} />
                <div className={styles.glow} />
              </>
            ) : isRouter ? (
              <>
                <FiberRouter />
                <div className={styles.glow} />
              </>
            ) : (
              <>
                <div className={styles.innerFrame} />
                <div className={styles.glow} />
              </>
            )}
            <div
              className={
                isTelon
                  ? styles.telonTopRow
                  : isVinilo ||
                      isNoche ||
                      isCielo ||
                      isTelevisor ||
                      isMiniaturas ||
                      isMultideporte ||
                      isCaja ||
                      isAlmacenamiento ||
                      isMuro ||
                      isMosaico ||
                      isAuriculares ||
                      isVentanas ||
                      isTorres ||
                      isRouter
                    ? styles.skinTopRow
                    : styles.topRow
              }
            >
              <span className={styles.kindLabel}>{kindLabel(expense.kind)}</span>
              <span className={styles.cycleLabel}>{cycle}</span>
            </div>
            {badge && (
              <div className={styles.badgeRow}>
                <span className={styles.badge}>{badge}</span>
              </div>
            )}
            {isTelon ? (
              <div className={styles.telonRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={TELON_SKIN.ring.color}
                  trackColor={TELON_SKIN.ring.track}
                  discBackground={TELON_SKIN.ring.disc}
                  glow={TELON_SKIN.ring.glow}
                />
              </div>
            ) : isVinilo ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={VINILO_SKIN.ring.color}
                  trackColor={VINILO_SKIN.ring.track}
                  discBackground={VINILO_SKIN.ring.disc}
                  glow={VINILO_SKIN.ring.glow}
                  numberColor={VINILO_SKIN.ring.numberColor}
                  unitColor={VINILO_SKIN.ring.unitColor}
                />
              </div>
            ) : isNoche ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={NOCHE_SKIN.ring.color}
                  trackColor={NOCHE_SKIN.ring.track}
                  discBackground={NOCHE_SKIN.ring.disc}
                  glow={NOCHE_SKIN.ring.glow}
                  numberColor={NOCHE_SKIN.ring.numberColor}
                  unitColor={NOCHE_SKIN.ring.unitColor}
                />
              </div>
            ) : isCielo ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={CIELO_SKIN.ring.color}
                  trackColor={CIELO_SKIN.ring.track}
                  discBackground={CIELO_SKIN.ring.disc}
                  glow={CIELO_SKIN.ring.glow}
                  numberColor={CIELO_SKIN.ring.numberColor}
                  unitColor={CIELO_SKIN.ring.unitColor}
                />
              </div>
            ) : isTelevisor ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={TELEVISOR_SKIN.ring.color}
                  trackColor={TELEVISOR_SKIN.ring.track}
                  discBackground={TELEVISOR_SKIN.ring.disc}
                  discShadow={TELEVISOR_SKIN.ring.discShadow}
                  ticks={{
                    count: TELEVISOR_SKIN.dial.ticks,
                    color: TELEVISOR_SKIN.dial.tickColor,
                    outset: TELEVISOR_SKIN.dial.outset,
                  }}
                />
              </div>
            ) : isMiniaturas ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={MINIATURAS_SKIN.ring.color}
                  trackColor={MINIATURAS_SKIN.ring.track}
                  discBackground={MINIATURAS_SKIN.ring.disc}
                  discShadow={MINIATURAS_SKIN.ring.discShadow}
                />
              </div>
            ) : isMultideporte ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={MULTIDEPORTE_SKIN.ring.color}
                  trackColor={MULTIDEPORTE_SKIN.ring.track}
                  discBackground={MULTIDEPORTE_SKIN.ring.disc}
                  discShadow={MULTIDEPORTE_SKIN.ring.discShadow}
                />
              </div>
            ) : isCaja ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={CAJA_SKIN.ring.color}
                  trackColor={CAJA_SKIN.ring.track}
                  discBackground={CAJA_SKIN.ring.disc}
                  discShadow={CAJA_SKIN.ring.discShadow}
                />
              </div>
            ) : isAlmacenamiento ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={ALMACENAMIENTO_SKIN.ring.color}
                  trackColor={ALMACENAMIENTO_SKIN.ring.track}
                  discBackground={ALMACENAMIENTO_SKIN.ring.disc}
                  discShadow={ALMACENAMIENTO_SKIN.ring.discShadow}
                />
              </div>
            ) : isMuro ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={MURO_SKIN.ring.color}
                  trackColor={MURO_SKIN.ring.track}
                  discBackground={MURO_SKIN.ring.disc}
                  discShadow={MURO_SKIN.ring.discShadow}
                />
              </div>
            ) : isMosaico ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={MOSAICO_SKIN.ring.color}
                  trackColor={MOSAICO_SKIN.ring.track}
                  discBackground={MOSAICO_SKIN.ring.disc}
                  discShadow={MOSAICO_SKIN.ring.discShadow}
                />
              </div>
            ) : isAuriculares ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={AURICULARES_SKIN.ring.color}
                  trackColor={AURICULARES_SKIN.ring.track}
                  discBackground={AURICULARES_SKIN.ring.disc}
                  discShadow={AURICULARES_SKIN.ring.discShadow}
                />
              </div>
            ) : isVentanas ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={VENTANAS_SKIN.ring.color}
                  trackColor={VENTANAS_SKIN.ring.track}
                  discBackground={VENTANAS_SKIN.ring.disc}
                  discShadow={VENTANAS_SKIN.ring.discShadow}
                />
              </div>
            ) : isTorres ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={TORRES_SKIN.ring.color}
                  trackColor={TORRES_SKIN.ring.track}
                  discBackground={TORRES_SKIN.ring.disc}
                  discShadow={TORRES_SKIN.ring.discShadow}
                />
              </div>
            ) : isRouter ? (
              <div className={styles.skinRingWrap}>
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={ROUTER_SKIN.ring.color}
                  trackColor={ROUTER_SKIN.ring.track}
                  discBackground={ROUTER_SKIN.ring.disc}
                  discShadow={ROUTER_SKIN.ring.discShadow}
                />
              </div>
            ) : (
              <div className={styles.middleRow}>
                <div className={styles.rosette} style={{ backgroundImage: rosetteBackground }} />
                <DaysRing
                  progress={expense.cycleProgress ?? 0.04}
                  days={expense.daysUntilNextCharge ?? 0}
                  accentColor={expense.accentColor}
                />
              </div>
            )}
            <div className={isSkinned ? styles.skinBottomRow : styles.bottomRow}>
              <div className={styles.bottomLeft}>
                <span className={styles.iconBadge} style={{ color: iconColor }}>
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
                    : expense.isEstimate
                      ? "AL MES · VARIABLE"
                      : "AL MES"}
                </p>
              </div>
            </div>
          </div>

          <div className={backFaceClass} style={{ ...faceVars, backgroundImage: backBackgroundImage }}>
            {isTelon ? (
              <div className={styles.telonCenefa} aria-hidden="true" style={{ background: TELON_SKIN.cenefa }} />
            ) : isVinilo ? (
              <VinylDisc
                size={VINILO_SKIN.disc.size}
                left={VINILO_SKIN.disc.left}
                top={VINILO_SKIN.disc.top}
                background={VINILO_SKIN.disc.background}
                shadow={VINILO_SKIN.disc.shadow}
                secondsPerTurn={VINILO_SKIN.disc.secondsPerTurn}
              />
            ) : isNoche ? (
              <NightSky />
            ) : isCielo ? (
              <CloudField />
            ) : isTelevisor ? (
              <TvScreen />
            ) : isMiniaturas ? (
              <ThumbFeed />
            ) : isMultideporte ? (
              <SportsCycle />
            ) : isCaja ? (
              <>
                <PackingTape />
                <div className={styles.skinVeil} style={{ background: CAJA_SKIN.vignette }} />
              </>
            ) : isAlmacenamiento ? (
              <div className={styles.skinVeil} style={{ background: ALMACENAMIENTO_SKIN.veil }} />
            ) : isMuro ? (
              <>
                <PosterWall />
                <div className={styles.skinVeil} style={{ background: MURO_SKIN.sideVeil }} />
                <div className={styles.skinVeil} style={{ background: MURO_SKIN.edgeVeil }} />
              </>
            ) : isMosaico ? (
              <div className={styles.skinVeil} style={{ background: MOSAICO_SKIN.veil }} />
            ) : isAuriculares ? (
              <div className={styles.skinVeil} style={{ background: AURICULARES_SKIN.veil }} />
            ) : isVentanas ? null : isTorres ? (
              <PowerLines towers={false} />
            ) : isRouter ? null : (
              <>
                <div className={styles.innerFrame} />
                <div className={styles.backBand} />
              </>
            )}
            <div
              className={
                isTelevisor
                  ? `${styles.backTop} ${styles.televisorBackTop}`
                  : isSkinned
                    ? `${styles.backTop} ${styles.skinBackTop}`
                    : styles.backTop
              }
            >
              <div>
                <span className={styles.kindLabel}>Coste anual</span>
                <p className={styles.backDetail}>{chargesPerYearDetail(expense)}</p>
              </div>
              {!isVinilo &&
                !isNoche &&
                !isCielo &&
                !isTelevisor &&
                !isMiniaturas &&
                !isMultideporte &&
                !isCaja &&
                !isAlmacenamiento &&
                !isMuro &&
                !isMosaico &&
                !isAuriculares &&
                !isVentanas &&
                !isTorres &&
                !isRouter && <p className={`${styles.backMultiplier} tabular-nums`}>×{expense.chargesPerYear}</p>}
            </div>
            {isVinilo ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.viniloBackLabel}
                  style={{ background: VINILO_SKIN.ring.disc, boxShadow: VINILO_SKIN.ring.glow }}
                >
                  <span className={styles.viniloBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isNoche ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.nocheBackLabel}
                  style={{ background: NOCHE_SKIN.ring.disc, boxShadow: NOCHE_SKIN.ring.glow }}
                >
                  <span className={styles.nocheBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isCielo ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.cieloBackLabel}
                  style={{ background: CIELO_SKIN.ring.disc, boxShadow: CIELO_SKIN.ring.glow }}
                >
                  <span className={styles.cieloBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isTelevisor ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.televisorBackLabel}
                  style={{ background: TELEVISOR_SKIN.ring.disc, boxShadow: TELEVISOR_SKIN.ring.discShadow }}
                >
                  <DialTicks
                    count={TELEVISOR_SKIN.dial.ticks}
                    color={TELEVISOR_SKIN.dial.tickColor}
                    outset={TELEVISOR_SKIN.dial.outset}
                  />
                  <span className={styles.televisorBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isMiniaturas ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.miniaturasBackLabel}
                  style={{ background: MINIATURAS_SKIN.ring.disc, boxShadow: MINIATURAS_SKIN.ring.discShadow }}
                >
                  <span className={styles.miniaturasBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isMultideporte ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.multideporteBackLabel}
                  style={{ background: MULTIDEPORTE_SKIN.ring.disc, boxShadow: MULTIDEPORTE_SKIN.ring.discShadow }}
                >
                  <span className={styles.multideporteBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isCaja ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.cajaBackLabel}
                  style={{ background: CAJA_SKIN.ring.disc, boxShadow: CAJA_SKIN.ring.discShadow }}
                >
                  <span className={styles.cajaBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isAlmacenamiento ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.almacenamientoBackLabel}
                  style={{ background: ALMACENAMIENTO_SKIN.ring.disc, boxShadow: ALMACENAMIENTO_SKIN.ring.discShadow }}
                >
                  <span className={styles.almacenamientoBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isMuro ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.muroBackLabel}
                  style={{ background: MURO_SKIN.ring.disc, boxShadow: MURO_SKIN.ring.discShadow }}
                >
                  <span className={styles.muroBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isMosaico ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.mosaicoBackLabel}
                  style={{ background: MOSAICO_SKIN.ring.disc, boxShadow: MOSAICO_SKIN.ring.discShadow }}
                >
                  <span className={styles.mosaicoBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isAuriculares ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.auricularesBackLabel}
                  style={{ background: AURICULARES_SKIN.ring.disc, boxShadow: AURICULARES_SKIN.ring.discShadow }}
                >
                  <span className={styles.auricularesBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isVentanas ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.ventanasBackLabel}
                  style={{ background: VENTANAS_SKIN.ring.disc, boxShadow: VENTANAS_SKIN.ring.discShadow }}
                >
                  <span className={styles.ventanasBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isTorres ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.torresBackLabel}
                  style={{ background: TORRES_SKIN.ring.disc, boxShadow: TORRES_SKIN.ring.discShadow }}
                >
                  <span className={styles.torresBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : isRouter ? (
              <div className={styles.skinRingWrap}>
                <div
                  className={styles.routerBackLabel}
                  style={{ background: ROUTER_SKIN.ring.disc, boxShadow: ROUTER_SKIN.ring.discShadow }}
                >
                  <span className={styles.routerBackLabelText}>×{expense.chargesPerYear}</span>
                </div>
              </div>
            ) : (
              !isTelon && <div className={styles.middleRow} />
            )}
            <div className={isSkinned ? styles.skinBottomRow : styles.bottomRow}>
              <div className={styles.bottomLeft}>
                <span className={styles.iconBadge} style={{ color: iconColor }}>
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

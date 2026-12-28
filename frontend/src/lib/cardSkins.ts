// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

export type CardSkin = "default" | "telon" | "vinilo";

// Decided purely in the frontend, by catalogId — never stored in the database (spec: "Si un
// gasto no tiene piel, usa 'default'"). Add more entries here as more services get their own skin.
const SKIN_BY_CATALOG_ID: Partial<Record<string, CardSkin>> = {
  netflix: "telon",
  spotify: "vinilo",
};

export function getCardSkin(catalogId: string | null): CardSkin {
  return (catalogId ? SKIN_BY_CATALOG_ID[catalogId] : undefined) ?? "default";
}

// "Telón" — Netflix's own skin (design reference: NetflixTarjetas.dc.html, variant "01 ·
// Telón"): a red velvet theater curtain instead of the default per-kind card background. The
// gradients are long CSS, not Tailwind-expressible, so they live here as plain strings and get
// applied via inline `style` — exactly as the design doc's own §10 sample does.
export const TELON_SKIN = {
  // §4 — the curtain itself: stage-floor darkening, a warm top-left spotlight, a vignette, and
  // the repeating velvet folds underneath.
  front: [
    "linear-gradient(0deg, rgba(0,0,0,0.8) 0%, rgba(0,0,0,0.38) 34%, rgba(0,0,0,0) 58%)",
    "radial-gradient(70% 95% at 30% 12%, rgba(255,226,218,0.24) 0%, rgba(255,226,218,0) 70%)",
    "radial-gradient(130% 100% at 50% 30%, rgba(0,0,0,0) 52%, rgba(0,0,0,0.6) 100%)",
    "repeating-linear-gradient(90deg, #4A0207 0px, #9E0610 9px, #E50914 17px, #FF4A52 20px, #E50914 23px, #9E0610 33px, #4A0207 42px)",
  ].join(", "),
  // §7 — one extra darkening layer on top of the same curtain, for the back face.
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  // §5 — the top cenefa: solid band, 1px highlight line, and the repeating scalloped fringe.
  // A `background` shorthand (not `backgroundImage`) because each layer carries its own
  // position/size/repeat.
  cenefa:
    "linear-gradient(rgba(255,130,130,0.55), rgba(255,130,130,0.55)) 0 29px / 100% 1px no-repeat, " +
    "linear-gradient(180deg, #5E0209 0%, #C80811 60%, #8A040C 100%) 0 0 / 100% 30px no-repeat, " +
    "radial-gradient(21px 22px at 50% 0, #B30610 0%, #B30610 94%, rgba(179,6,16,0) 100%) 0 30px / 42px 22px repeat-x",
  // §6 — the days ring: white progress on a near-black disc, with a red glow (the only card
  // whose ring isn't tinted with its own accent color — a red ring on red velvet wouldn't read).
  ring: {
    color: "#FFFFFF",
    track: "rgba(0, 0, 0, 0.45)",
    disc: "rgba(10, 2, 3, 0.72)",
    glow: "0 0 18px rgba(229, 9, 20, 0.55)",
    top: 66,
  },
  iconColor: "#FF4A52",
  textShadow: "0 1px 2px rgba(0, 0, 0, 0.5)",
} as const;

// "Vinilo" — Spotify's own skin (design reference: SpotifyTarjetas.dc.html, variant "01 ·
// Vinilo"): a black backdrop with a green halo and a spinning vinyl record peeking out from
// behind the days ring, which doubles as the record's label.
export const VINILO_SKIN = {
  // §4 — base black with a soft green halo top-left.
  front: [
    "linear-gradient(0deg, rgba(0,0,0,0.75) 0%, rgba(0,0,0,0) 42%)",
    "radial-gradient(70% 90% at 0% 0%, rgba(30,215,96,0.14) 0%, rgba(30,215,96,0) 60%)",
    // `background-image` only accepts images/gradients, never a bare color — a plain "#0E0E0E"
    // here would make this whole comma-separated value invalid, so the browser drops ALL of it
    // (leaving nothing but whatever's behind the card). A flat-color gradient keeps it valid.
    "linear-gradient(#0E0E0E, #0E0E0E)",
  ].join(", "),
  // §7 — one extra darkening layer on top of the same backdrop, for the back face.
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  // §5 — the disc itself: centered on the ring (ring at right:24/top:64, 98×98 ⇒ its center is
  // at x=337,y=113 ⇒ a 300×300 disc sits at left:187/top:-37), clipped by the card's own
  // `overflow: hidden`. Two light-reflection wedges on top of fine concentric grooves, so what
  // reads as "spinning" is the reflections sliding around, since the grooves are symmetric.
  disc: {
    size: 300,
    left: 187,
    top: -37,
    background: [
      "conic-gradient(from 20deg, rgba(255,255,255,0) 0deg, rgba(255,255,255,0.13) 28deg, rgba(255,255,255,0) 62deg, rgba(255,255,255,0) 200deg, rgba(255,255,255,0.09) 228deg, rgba(255,255,255,0) 262deg)",
      "repeating-radial-gradient(circle at 50% 50%, #111111 0px, #111111 2px, #1D1D1D 2.6px, #111111 3.4px)",
    ].join(", "),
    shadow: "inset 0 0 0 7px #0A0A0A, 0 0 0 1px rgba(255,255,255,0.06), 0 24px 44px rgba(0,0,0,0.6)",
    secondsPerTurn: 7,
  },
  // §6 — the days ring: green progress on the vinyl's own grooves, with a green record-label
  // disc (dark text — white wouldn't have enough contrast on this green) and a matching glow.
  ring: {
    color: "#1ED760",
    track: "rgba(255, 255, 255, 0.14)",
    disc: "radial-gradient(circle, #1ED760 0%, #1DB954 62%, #128A3E 100%)",
    glow: "0 0 22px rgba(30, 215, 96, 0.45)",
    numberColor: "#0B0B0B",
    unitColor: "rgba(0, 0, 0, 0.78)",
  },
  iconColor: "#1ED760",
  textShadow: "0 1px 2px rgba(0, 0, 0, 0.5)",
} as const;

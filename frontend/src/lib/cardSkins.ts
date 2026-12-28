// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

export type CardSkin = "default" | "telon";

// Decided purely in the frontend, by catalogId — never stored in the database (spec: "Si un
// gasto no tiene piel, usa 'default'"). Add more entries here as more services get their own skin.
const SKIN_BY_CATALOG_ID: Partial<Record<string, CardSkin>> = {
  netflix: "telon",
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

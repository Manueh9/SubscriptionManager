// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

export type CardSkin =
  | "default"
  | "telon"
  | "vinilo"
  | "noche"
  | "cielo"
  | "televisor"
  | "miniaturas"
  | "multideporte"
  | "caja"
  | "almacenamiento"
  | "muro"
  | "mosaico"
  | "auriculares"
  | "ventanas"
  | "torres"
  | "router";

// Decided purely in the frontend, by catalogId — never stored in the database (spec: "Si un
// gasto no tiene piel, usa 'default'"). Add more entries here as more services get their own
// skin. Keyed by catalogId, not by name or kind — e.g. a bank import tagged generic "apple"
// (Catalog/catalog.es.json's catch-all for any Apple charge) stays on the default card even if
// renamed to "iCloud+" by the user; only an expense actually linked to catalogId "icloud" gets it.
// Same reasoning keeps the generic "google" catalog entry (any other Google charge) off
// "almacenamiento" — only "google-one" specifically gets it.
const SKIN_BY_CATALOG_ID: Partial<Record<string, CardSkin>> = {
  netflix: "telon",
  spotify: "vinilo",
  "disney-plus": "noche",
  icloud: "cielo",
  "hbo-max": "televisor",
  "youtube-premium": "miniaturas",
  dazn: "multideporte",
  "amazon-prime": "caja",
  "google-one": "almacenamiento",
  filmin: "muro",
  "movistar-plus": "mosaico",
  audible: "auriculares",
  "microsoft-365": "ventanas",
  luz: "torres",
  "fibra-movil": "router",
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

// Fixed star field for "Noche estrellada" (§4/§10): [x%, y%, size px, opacity]. Fixed, not
// random, so the card looks the same on every render — one `radial-gradient` layer per star.
const NIGHT_STARS: [number, number, number, number][] = [
  [33.1, 14.0, 0.8, 0.5],
  [80.8, 10.2, 1.4, 0.5],
  [89.3, 18.2, 0.8, 0.95],
  [42.1, 19.9, 1.4, 0.95],
  [7.7, 41.3, 1.0, 0.5],
  [57.4, 30.2, 1.0, 0.5],
  [55.4, 12.8, 1.2, 0.65],
  [53.9, 41.7, 1.4, 0.65],
  [11.9, 41.7, 1.0, 0.8],
  [11.4, 51.0, 1.4, 0.5],
  [61.4, 36.8, 1.4, 0.95],
  [25.8, 15.9, 1.0, 0.5],
  [57.1, 38.7, 1.0, 0.95],
  [29.6, 68.7, 0.8, 0.95],
  [17.8, 26.6, 1.2, 0.95],
  [5.8, 48.1, 1.4, 0.8],
  [34.7, 27.1, 1.2, 0.95],
  [8.6, 10.2, 1.0, 0.95],
  [68.9, 8.3, 1.0, 0.95],
  [29.3, 29.5, 1.0, 0.5],
  [60.6, 36.6, 1.0, 0.8],
  [14.4, 20.3, 1.2, 0.95],
  [9.7, 33.6, 1.4, 0.8],
  [41.9, 27.7, 1.2, 0.65],
  [16.5, 15.6, 1.0, 0.65],
  [3.2, 58.9, 1.0, 0.8],
  [29.1, 13.6, 1.4, 0.8],
  [60.5, 25.0, 1.0, 0.5],
  [45.8, 61.5, 1.4, 0.95],
  [40.2, 30.0, 1.2, 0.95],
  [8.0, 8.4, 1.0, 0.95],
  [17.6, 26.4, 0.8, 0.5],
  [2.0, 14.0, 0.8, 0.8],
  [60.9, 8.6, 1.0, 0.95],
];

const star = ([x, y, size, a]: [number, number, number, number]) =>
  `radial-gradient(${size}px ${size}px at ${x}% ${y}%, rgba(235,242,255,${a}), rgba(235,242,255,0) 100%)`;

// "Noche estrellada" — Disney+'s own skin (design reference: DisneyTarjetas.dc.html, variant
// "01 · Noche estrellada"): a starry night sky (NightSky.tsx) with the days ring doubling as a
// full moon. Deliberately no curved light arc anywhere (shooting stars travel in a straight
// line) and no castle/characters — nothing that reads as the Disney brand mark.
export const NOCHE_SKIN = {
  // §4 — bottom darkening, the fixed star field, the moon's halo, a blue glow bottom-left, and
  // the sky gradient itself.
  front: [
    "linear-gradient(0deg, rgba(2,4,20,0.75) 0%, rgba(2,4,20,0) 42%)",
    ...NIGHT_STARS.map(star),
    "radial-gradient(60% 80% at 74% 34%, rgba(61,224,255,0.16) 0%, rgba(61,224,255,0) 70%)",
    "radial-gradient(55% 70% at 18% 85%, rgba(65,90,235,0.4) 0%, rgba(65,90,235,0) 70%)",
    "linear-gradient(160deg, #0B1A5C 0%, #070B2E 55%, #04061A 100%)",
  ].join(", "),
  // §7 — one extra darkening layer on top of the same sky, for the back face.
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  // §5.1 — three temporary fireworks (NightSky.tsx), each centered at (cx, cy) in card-local px.
  fireworks: [
    { cx: 96, cy: 92, size: 140, rgb: "61,224,255", delay: 2.6 },
    { cx: 214, cy: 56, size: 96, rgb: "220,232,255", delay: 2.9 },
    { cx: 176, cy: 128, size: 72, rgb: "110,134,255", delay: 3.3 },
  ],
  fireworkCycle: 9,
  // §5.2 — five twinkling four-point sparkles.
  twinkles: [
    { left: 46, top: 58, size: 18, delay: 0 },
    { left: 150, top: 40, size: 14, delay: 0.9 },
    { left: 222, top: 92, size: 20, delay: 1.6 },
    { left: 110, top: 118, size: 12, delay: 0.5 },
    { left: 258, top: 30, size: 12, delay: 2.1 },
  ],
  // §5.3 — two shooting stars (ShootingStar.tsx), same 6s cycle, offset 3s apart.
  shootingStars: [
    { left: 24, top: 14, angle: 13, travel: 300, tail: 120, delay: 1.0, dust: 5 },
    { left: 150, top: 46, angle: 28, travel: 140, tail: 70, delay: 4.0, dust: 3 },
  ],
  shootingCycle: 6,
  // §6 — the days ring: cyan progress around a full moon, with dark-blue text (white wouldn't
  // have enough contrast on the moon's pale disc).
  ring: {
    color: "#3DE0FF",
    track: "rgba(255, 255, 255, 0.16)",
    disc: "radial-gradient(circle at 38% 34%, #FFFFFF 0%, #E3EBFF 42%, #A9BCF2 100%)",
    glow: "0 0 30px rgba(190, 214, 255, 0.6), 0 0 70px rgba(61, 224, 255, 0.25)",
    numberColor: "#0A1340",
    unitColor: "rgba(10, 19, 64, 0.8)",
  },
  iconColor: "#7FE9FF",
  textShadow: "0 1px 2px rgba(0, 0, 0, 0.5)",
} as const;

// "Cielo de día" — iCloud+'s own skin (design reference: ICloudTarjetas.dc.html, variant "01 ·
// Cielo de día"): a daytime blue sky with drifting clouds (DriftingCloud.tsx), the only "day"
// card in the wallet. The sun-glow sits centered on the ring, not higher up, so the white
// "mensual" text in the top row stays over deep blue and legible (§4's own note).
export const CIELO_SKIN = {
  // §4 — bottom darkening (for the white text), the sun glow behind the ring, and the sky.
  front: [
    "linear-gradient(0deg, rgba(6,24,60,0.7) 0%, rgba(6,24,60,0) 45%)",
    "radial-gradient(45% 60% at 82% 44%, rgba(255,255,255,0.42) 0%, rgba(255,255,255,0) 60%)",
    "linear-gradient(180deg, #1C64D6 0%, #3B8EF0 55%, #6DB8F7 100%)",
  ].join(", "),
  // §7 — one extra darkening layer on top of the same sky, for the back face.
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  // §5.2 — three clouds, back to front, each drifting side to side at its own pace (negative
  // delays start it mid-drift so the three are never in sync).
  clouds: [
    { left: 226, top: 40, w: 74, opacity: 0.9, duration: 14, delay: -3 },
    { left: 28, top: 62, w: 132, opacity: 1, duration: 11, delay: 0 },
    { left: 166, top: 116, w: 104, opacity: 0.95, duration: 13, delay: -6 },
  ],
  cloudShadow: "drop-shadow(0 8px 10px rgba(8, 40, 110, 0.25))",
  driftPx: 24,
  // §6 — the days ring: a white progress arc (reads better on this sky than the accent color
  // would) around a cloud-white disc, with navy text (white has no contrast on this disc).
  ring: {
    color: "#FFFFFF",
    track: "rgba(10, 40, 110, 0.28)",
    disc: "radial-gradient(circle at 40% 35%, #FFFFFF 0%, #EAF5FF 60%, #C9E4FF 100%)",
    glow: "0 0 26px rgba(255, 255, 255, 0.65)",
    numberColor: "#0B3A7A",
    unitColor: "rgba(11, 58, 122, 0.8)",
  },
  iconColor: "#D6ECFF",
  iconBg: "rgba(6, 24, 60, 0.45)",
  // The only skin whose text shadow isn't black — a navy shadow reads better against this
  // bright sky than the other skins' shared `rgba(0,0,0,0.5)` would.
  textShadow: "0 1px 2px rgba(6, 24, 60, 0.45)",
} as const;

// "Televisor" — HBO Max's own skin (design reference: HBOMaxTarjetas.dc.html, variant "02 ·
// Televisor"): black and white, matching the brand's palette since 2025 — a tube TV playing
// static (TvScreen.tsx) stands in for the old logo, and the days ring becomes a channel dial
// (DialTicks.tsx, used both inside DaysRing on the front and standalone on the back label).
export const TELEVISOR_SKIN = {
  // §4 — bottom darkening, a faint glow off the screen, and the base.
  front: [
    "linear-gradient(0deg, rgba(0,0,0,0.6) 0%, rgba(0,0,0,0) 40%)",
    "radial-gradient(80% 90% at 30% 45%, rgba(255,255,255,0.06) 0%, rgba(255,255,255,0) 70%)",
    "linear-gradient(135deg, #1A1A1A 0%, #0A0A0A 100%)",
  ].join(", "),
  // §7 — one extra darkening layer on top of the same background, for the back face.
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  // §6 — the days ring, doubling as the dial: white progress around a dark "mando" disc, with
  // its own relief shadow, plus the 24-tick dial ring (DialTicks.tsx) around the outside.
  ring: {
    color: "#FFFFFF",
    track: "rgba(255, 255, 255, 0.14)",
    disc: "radial-gradient(circle at 40% 35%, #2B2B2B 0%, #0E0E0E 70%)",
    discShadow: "0 4px 10px rgba(0, 0, 0, 0.6), inset 0 1px 0 rgba(255, 255, 255, 0.12)",
  },
  dial: { ticks: 24, tickColor: "rgba(255, 255, 255, 0.4)", outset: 9 },
  iconColor: "#EDEDED",
  iconBg: "rgba(0, 0, 0, 0.5)",
  textShadow: "0 1px 2px rgba(0, 0, 0, 0.5)",
} as const;

// Fixed feed for "Miniaturas" (§5.2) — always the same 25 thumbnails, so the card looks the
// same every time. `g` indexes MINIATURAS_SKIN.feed.palette, `d` is the duration label, `w` the
// optional "watched" percentage.
const FEED_THUMBS = [
  { g: 4, d: "48:22" },
  { g: 7, d: "16:41", w: 50 },
  { g: 1, d: "24:30" },
  { g: 1, d: "37:15", w: 57 },
  { g: 6, d: "18:11" },
  { g: 2, d: "5:08" },
  { g: 2, d: "9:00" },
  { g: 3, d: "14:10" },
  { g: 5, d: "13:34" },
  { g: 2, d: "45:12" },
  { g: 4, d: "2:23" },
  { g: 4, d: "5:21", w: 30 },
  { g: 5, d: "5:19" },
  { g: 7, d: "45:20", w: 90 },
  { g: 2, d: "4:16" },
  { g: 5, d: "26:01" },
  { g: 5, d: "25:37" },
  { g: 0, d: "46:11" },
  { g: 1, d: "16:59" },
  { g: 5, d: "33:22" },
  { g: 7, d: "7:37" },
  { g: 4, d: "3:27" },
  { g: 3, d: "22:32" },
  { g: 5, d: "18:59" },
  { g: 4, d: "44:20", w: 40 },
] as const;

// "Miniaturas" — YouTube Premium's own skin (design reference: YouTubeTarjetas.dc.html,
// variant "03 · Miniaturas"): a slowly-scrolling, tilted grid of video thumbnails behind a
// darkening veil (ThumbFeed.tsx), identified by the duration labels and "watched" bars rather
// than YouTube's own logo or play button.
export const MINIATURAS_SKIN = {
  // §4 — almost-black, same as YouTube's own dark mode. A flat-color gradient (not a bare hex
  // string) because `background-image` only accepts images/gradients — see VINILO_SKIN.front's
  // own comment above for why a plain color here would silently drop the whole declaration.
  front: "linear-gradient(#0F0F0F, #0F0F0F)",
  // §7 — one extra darkening layer on top of the same backdrop, for the back face.
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  feed: {
    left: -60,
    top: -80,
    width: 600,
    height: 460,
    rotate: -10,
    columns: 5,
    thumbW: 104,
    thumbH: 58,
    gap: 12,
    radius: 8,
    seconds: 40,
    thumbs: FEED_THUMBS,
    palette: [
      ["#5A0A16", "#1E1E1E"],
      ["#3A3A3A", "#151515"],
      ["#7A1A10", "#2A0A0A"],
      ["#24324A", "#0F141E"],
      ["#4A3A20", "#1A140A"],
      ["#2E2E2E", "#0F0F0F"],
      ["#8A0F24", "#2A0610"],
      ["#1E3A32", "#0A1612"],
    ],
    watchedColor: "#FF0033",
    // §5.3 — darker at the bottom/top (name+price, kind labels) than in the middle, where the
    // feed should read clearly.
    veil: "linear-gradient(0deg, rgba(15,15,15,0.95) 0%, rgba(15,15,15,0.55) 40%, rgba(15,15,15,0.35) 70%, rgba(15,15,15,0.7) 100%)",
  },
  // §6 — the days ring: red progress, and a disc opaque enough to blot out the feed passing
  // behind it.
  ring: {
    color: "#FF0033",
    track: "rgba(255, 255, 255, 0.16)",
    disc: "rgba(15, 15, 15, 0.92)",
    discShadow: "0 0 18px rgba(0, 0, 0, 0.6)",
  },
  iconColor: "#FF0033",
  iconBg: "rgba(15, 15, 15, 0.8)",
  // Stronger than the other skins' shared shadow — this skin's text sits directly over the
  // moving thumbnail feed, not a calmer background.
  textShadow: "0 1px 3px rgba(0, 0, 0, 0.85)",
} as const;

// "Multideporte" — DAZN's own skin (design reference: DAZNTarjetas.dc.html, variant "02 ·
// Multideporte"): a 12s cycle through three sports scenes (SportsCycle.tsx — pitch, court,
// track), wiped in and out with a lime diagonal transition. All the scene geometry itself
// (pitch lines, court lines, track curve) is fixed layout, not configurable data, so it lives
// directly in SportsCycle.module.css — this object only holds what SubscriptionCard.tsx's
// shared skin logic needs: the flat background, the ring, and the icon.
export const MULTIDEPORTE_SKIN = {
  // §4 — a flat-color gradient (not a bare hex string) for the same reason as
  // VINILO_SKIN.front/MINIATURAS_SKIN.front: `background-image` rejects plain colors outright.
  front: "linear-gradient(#0D161D, #0D161D)",
  // §8 — one extra darkening layer on top of the same backdrop, for the back face.
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  // §7 — the days ring: lime progress, doubling as the center circle/curve of all three
  // scenes, with a disc opaque enough to blot out whatever scene is passing behind it.
  ring: {
    color: "#F7FF1A",
    track: "rgba(255, 255, 255, 0.18)",
    disc: "rgba(10, 16, 20, 0.92)",
    discShadow: "0 0 18px rgba(0, 0, 0, 0.45)",
  },
  iconColor: "#F7FF1A",
  iconBg: "rgba(0, 0, 0, 0.42)",
  textShadow: "0 1px 3px rgba(0, 0, 0, 0.85)",
} as const;

// Barcode bar/gap widths in px, alternating starting with a bar — fixed and decorative, never
// swapped for anything real (§5.2's own note: "el número de pedido no es un dato real").
export const BOX_BARCODE = [
  3, 1, 2, 1, 1, 3, 2, 1, 3, 1, 2, 2, 1, 3, 1, 1, 2, 3, 1, 2, 1, 3, 2, 1, 1, 2, 3, 1, 2, 1,
] as const;

// "Caja" — Amazon Prime's own skin (design reference: AmazonPrimeTarjetas.dc.html, variant
// "01 · Caja"): a shipping box's cardboard lid, crossed by packing tape (PackingTape.tsx) with
// a shipping label (ShippingLabel.tsx) stuck on top — the first (and so far only) skin with
// dark text, since it's the only light-background card. §10 asks for the text colors to live
// here as data (`text`/`textMuted`/`labelColor`) rather than as `isCaja` exceptions in
// SubscriptionCard — they're applied as the `--skin-text*` CSS custom properties in
// SubscriptionCard.module.css, which every other skin leaves unset and so falls back to white.
export const CAJA_SKIN = {
  // §4 — corrugated-cardboard ribbing, a soft light top-left, and the cardboard gradient.
  front: [
    "repeating-linear-gradient(0deg, rgba(90,55,20,0.07) 0px, rgba(90,55,20,0.07) 1px, rgba(0,0,0,0) 1px, rgba(0,0,0,0) 4px)",
    "radial-gradient(80% 90% at 30% 30%, rgba(255,235,200,0.28) 0%, rgba(255,235,200,0) 70%)",
    "linear-gradient(135deg, #C99A62 0%, #B4844C 100%)",
  ].join(", "),
  vignette: "radial-gradient(130% 110% at 50% 45%, rgba(0,0,0,0) 55%, rgba(60,35,10,0.35) 100%)",
  // §7 — a much softer darkening than the other skins' backOverlay, because this skin's text
  // is dark, not white.
  backOverlay: "linear-gradient(180deg, rgba(60,35,10,0.06), rgba(60,35,10,0.18))",
  tape: {
    top: 128,
    height: 30,
    color: "#1A98FF",
    gloss: "linear-gradient(180deg, rgba(255,255,255,0.28) 0%, rgba(255,255,255,0) 38%, rgba(0,0,0,0.08) 100%)",
    text: "ENVÍO RÁPIDO",
    repeat: 6,
    textColor: "rgba(255, 255, 255, 0.92)",
  },
  shippingLabel: {
    left: 24,
    top: 54,
    width: 156,
    height: 54,
    rotate: -2,
    paper: "linear-gradient(180deg, #FBFAF6 0%, #EFECE4 100%)",
    ink: "#1A1A1A",
    badge: "1D",
    badgeColor: "#1A98FF",
    order: "N.º 402-7718-112",
    barcode: BOX_BARCODE,
  },
  text: "#2A1A0A",
  textMuted: "rgba(42, 26, 10, 0.72)",
  labelColor: "rgba(42, 26, 10, 0.78)",
  // §6 — the days ring: Prime blue progress around a dark disc, standing out against the
  // cardboard.
  ring: {
    color: "#1A98FF",
    track: "rgba(255, 255, 255, 0.18)",
    disc: "rgba(35, 47, 62, 0.96)",
    discShadow: "0 4px 12px rgba(60, 35, 10, 0.45)",
  },
  iconColor: "#0F6FC6",
  iconBg: "rgba(42, 26, 10, 0.1)",
  iconBorder: "rgba(42, 26, 10, 0.28)",
} as const;

// §5.1/§10 — the storage bar's segments, always these same proportions. Decorative only: the
// app has no idea how much of anyone's storage is actually used (§1's own note), so this is
// never computed from expense data.
export const GOOGLE_ONE_STORAGE = [
  { name: "Drive", color: "#4285F4", share: 44 },
  { name: "Gmail", color: "#EA4335", share: 16 },
  { name: "Fotos", color: "#FBBC04", share: 22 },
  { name: null, color: "rgba(255, 255, 255, 0.14)", share: 18 },
] as const;

// "Almacenamiento" — Google One's own skin (design reference: GoogleOneTarjetas.dc.html,
// variant "01 · Almacenamiento"): a dark-gray card with Google One's own storage-split bar
// (StorageBar.tsx) standing in for its logo — the screen the product is actually about.
export const ALMACENAMIENTO_SKIN = {
  // §4 — a soft blue glow behind the bar, over the dark-gray base.
  front: [
    "radial-gradient(70% 90% at 25% 40%, rgba(66,133,244,0.12) 0%, rgba(66,133,244,0) 70%)",
    "linear-gradient(135deg, #202124 0%, #17181B 100%)",
  ].join(", "),
  veil: "linear-gradient(0deg, rgba(0,0,0,0.5) 0%, rgba(0,0,0,0) 40%)",
  // §7 — one extra darkening layer on top of the same backdrop, for the back face.
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  storage: {
    left: 24,
    top: 104,
    width: 240,
    height: 10,
    gap: 3,
    radius: 5,
    legendTop: 128,
    legendGap: 16,
    legendColor: "rgba(255, 255, 255, 0.78)",
    growSeconds: 0.9,
    firstDelay: 0.5,
    stagger: 0.12,
    segments: GOOGLE_ONE_STORAGE,
  },
  // §6 — the days ring: Google blue progress around a near-black disc with a blue glow.
  ring: {
    color: "#4285F4",
    track: "rgba(255, 255, 255, 0.14)",
    disc: "rgba(32, 33, 36, 0.92)",
    discShadow: "0 0 18px rgba(66, 133, 244, 0.35)",
  },
  iconColor: "#4285F4",
  iconBg: "rgba(255, 255, 255, 0.06)",
} as const;

// §5.2/§10 — fixed, invented posters: no real films, images, or people (§1's own note — real
// poster art would be copyrighted). `font: "anton"` titles are uppercase display type;
// `"fraunces"` ones reuse the app's own italic serif, already loaded.
export const FILMIN_POSTERS = [
  { bg: "linear-gradient(180deg, #1C2B4A 0%, #0B1224 100%)", title: "NOCHE", font: "anton", ink: "#F2EFE6", deco: "sun" },
  { bg: "linear-gradient(180deg, #E8D9C0 0%, #C9B596 100%)", title: "la isla", font: "fraunces", ink: "#2A2420", deco: "line" },
  { bg: "linear-gradient(180deg, #7A1E2B 0%, #3A0D16 100%)", title: "EL VIAJE", font: "anton", ink: "#F7E6D0", deco: "none" },
  { bg: "#F2E14C", title: "OTOÑO", font: "anton", ink: "#1A1A1A", deco: "band" },
  { bg: "linear-gradient(180deg, #2F4F3E 0%, #15261D 100%)", title: "Luz", font: "fraunces", ink: "#E9F2EA", deco: "sun" },
  { bg: "#ECE7DF", title: "MAR", font: "anton", ink: "#C9473F", deco: "line" },
  { bg: "linear-gradient(180deg, #5B3A6E 0%, #24152E 100%)", title: "ellas", font: "fraunces", ink: "#F5D6E6", deco: "none" },
  { bg: "#141418", title: "FRONTERA", font: "anton", ink: "#00FFA2", deco: "band" },
  { bg: "linear-gradient(180deg, #9CC3D9 0%, #4D7F9E 100%)", title: "VERANO", font: "anton", ink: "#FFFFFF", deco: "sun" },
  { bg: "#D96C3B", title: "la casa", font: "fraunces", ink: "#1A0E08", deco: "line" },
] as const;

// "Muro de carteles" — Filmin's own skin (design reference: FilminTarjetas.dc.html, variant
// "01 · Muro de carteles"): a slowly-scrolling, tilted wall of invented movie posters
// (PosterWall.tsx) behind Filmin's own dark-navy veils and mint ring.
export const MURO_SKIN = {
  front: "linear-gradient(#03030B, #03030B)",
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  wall: {
    left: -40,
    top: -80,
    width: 580,
    height: 440,
    rotate: -12,
    columns: 7,
    rows: 4,
    posterW: 62,
    posterH: 93,
    gap: 10,
    radius: 4,
    seconds: 48,
    posters: FILMIN_POSTERS,
  },
  // §4.3/§4.4 — dark to the left (where the wall is nearly opaque), lighter where the ring
  // sits, plus top/bottom darkening for the labels and bottom row.
  sideVeil:
    "linear-gradient(90deg, rgba(3,3,11,0.97) 0%, rgba(3,3,11,0.88) 34%, rgba(3,3,11,0.42) 68%, rgba(3,3,11,0.58) 100%)",
  edgeVeil:
    "linear-gradient(0deg, rgba(3,3,11,0.7) 0%, rgba(3,3,11,0) 42%), linear-gradient(180deg, rgba(3,3,11,0.82) 0%, rgba(3,3,11,0.4) 16%, rgba(3,3,11,0) 32%)",
  posterFonts: { anton: "Anton, 'Arial Narrow', Impact, sans-serif", fraunces: "var(--font-serif)" },
  ring: {
    color: "#00FFA2",
    track: "rgba(255, 255, 255, 0.14)",
    disc: "rgba(3, 3, 11, 0.92)",
    discShadow: "0 0 18px rgba(0, 255, 162, 0.25)",
  },
  iconColor: "#00FFA2",
  iconBg: "rgba(255, 255, 255, 0.06)",
} as const;

// §5.1 — the four channel screens, in reading order (the zapping frame's own keyframes in
// ChannelMosaic.module.css visit them in this same order: fútbol, cine, series, tenis).
export const MOVISTAR_SCREENS = [
  { label: "Fútbol", scene: "futbol", x: 24, y: 52 },
  { label: "Cine", scene: "cine", x: 144, y: 52 },
  { label: "Series", scene: "series", x: 24, y: 118 },
  { label: "Tenis", scene: "tenis", x: 144, y: 118 },
] as const;

// "Mosaico" — Movistar Plus's own skin (design reference: MovistarPlusTarjetas.dc.html,
// variant "04 · Mosaico"): a 2×2 mosaic of channel screens (ChannelMosaic.tsx) with an
// electric-blue "zapping" frame jumping between them, like changing channels with the remote.
export const MOSAICO_SKIN = {
  front: "linear-gradient(135deg, #0B0D12 0%, #000000 100%)",
  veil: "linear-gradient(0deg, rgba(0,0,0,0.75) 0%, rgba(0,0,0,0) 42%)",
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  mosaic: {
    screenW: 112,
    screenH: 58,
    screens: MOVISTAR_SCREENS,
  },
  // §6 — the days ring: a lighter blue than the mosaic frame's own, so it still reads clearly
  // against the black card.
  ring: {
    color: "#3D86FF",
    track: "rgba(255, 255, 255, 0.14)",
    disc: "rgba(0, 0, 0, 0.92)",
    discShadow: "0 0 18px rgba(0, 96, 255, 0.35)",
  },
  iconColor: "#3D86FF",
  iconBg: "rgba(255, 255, 255, 0.06)",
} as const;

// "Auriculares" — Audible's own skin (design reference: AudibleTarjetas.dc.html, variant
// "04 · Auriculares"): a pair of headphones spans the whole card, the days ring standing in
// for the right earcup (Headphones.tsx draws the headband, left earcup, and sound waves;
// SubscriptionCard.tsx styles the DaysRing to match the left cup so both read as one pair).
export const AURICULARES_SKIN = {
  // §4 — a soft amber glow between the cups, over a near-black base.
  front: [
    "radial-gradient(70% 90% at 50% 40%, rgba(255,178,52,0.08) 0%, rgba(255,178,52,0) 70%)",
    "linear-gradient(135deg, #111318 0%, #000000 100%)",
  ].join(", "),
  veil: "linear-gradient(0deg, rgba(0,0,0,0.72) 0%, rgba(0,0,0,0) 42%)",
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  // §5.1 — the headband arc, from the top of the left cup (73,74) to the right cup/ring
  // (337,74), passing through its peak around (205,29) — between "SUSCRIPCIÓN" and "mensual".
  headband: {
    path: "M73 74 C 73 14, 337 14, 337 74",
    color: "#1E2128",
    width: 14,
    edge: "rgba(255,255,255,0.16)",
    yoke: "#2A2E36",
  },
  // §5.2 — the left (decorative) cup: same body as the ring's own disc, plus a pulsing amber
  // ring and a speaker grille, so it reads as the ring's twin.
  leftCup: {
    left: 24,
    top: 64,
    size: 98,
    body: "radial-gradient(circle at 40% 35%, #2C3038 0%, #121418 70%)",
    bodyShadow: "0 10px 22px rgba(0,0,0,0.6), inset 0 1px 0 rgba(255,255,255,0.1)",
    ringColor: "#FFB234",
    ringWidth: 6,
    ringGlow: "0 0 18px rgba(255,178,52,0.45)",
    pulseSeconds: 2.4,
    grille: "repeating-radial-gradient(circle, rgba(255,255,255,0.12) 0 1px, rgba(255,255,255,0) 1px 4px)",
  },
  // §5.4 — three sound-wave arcs between the cups, lighting up small-to-large in sequence.
  waves: [
    { cx: 138, size: 24, delay: 0 },
    { cx: 160, size: 40, delay: 0.3 },
    { cx: 182, size: 56, delay: 0.6 },
  ],
  waveColor: "rgba(255, 178, 52, 0.85)",
  // §6/§5.3 — the days ring, styled to match the left cup's own body exactly.
  ring: {
    color: "#FFB234",
    track: "rgba(255, 255, 255, 0.14)",
    disc: "radial-gradient(circle at 40% 35%, #2C3038 0%, #121418 70%)",
    discShadow: "0 10px 22px rgba(0,0,0,0.6), 0 0 18px rgba(255,178,52,0.35)",
  },
  iconColor: "#FFB234",
  iconBg: "rgba(255, 255, 255, 0.06)",
} as const;

// §1/§5.1 — the five cascading windows, in the order they come to the front. File names are
// generic placeholders (§1's own note: no Word/Excel/PowerPoint/Outlook/OneNote icons or
// branding — only the title bar's own color and what's drawn inside identify each app).
export const M365_WINDOWS = [
  { id: "doc", title: "Carta.docx", color: "#185ABD" },
  { id: "sheet", title: "Gastos.xlsx", color: "#107C41" },
  { id: "slides", title: "Ideas.pptx", color: "#C43E1C" },
  { id: "mail", title: "Bandeja de entrada", color: "#0F6CBD" },
  { id: "notes", title: "Mis notas", color: "#7719AA" },
] as const;

// "Ventanas" — Microsoft 365's own skin (design reference: Microsoft365Tarjetas.dc.html,
// variant "04 · Ventanas"): five desktop windows cascading like Windows' own "Cascade"
// button, one at a time stepping to the front every 2.4s of a 12s loop, each doing its own
// small animation while it's there (WindowCascade.tsx). The ring and icon use a neutral blue,
// since every app color already appears in its own window.
export const VENTANAS_SKIN = {
  front: [
    "radial-gradient(70% 90% at 35% 50%, rgba(122,167,255,0.14) 0%, rgba(122,167,255,0) 70%)",
    "linear-gradient(135deg, #1A1A1F 0%, #0B0B0E 100%)",
  ].join(", "),
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  windows: M365_WINDOWS,
  cascade: {
    left: 30,
    top: 62,
    width: 168,
    height: 98,
    radius: 7,
    titleBarHeight: 15,
    body: "#FAFAFA",
    cycleSeconds: 12,
    stepSeconds: 2.4,
    // §5.2 — the five cascade slots (front, three receding behind it, one hidden at the
    // back where an exiting window reappears), used as each window's reduced-motion fallback
    // pose (the CSS `cascada` keyframe overrides these while animating).
    slots: {
      F: { transform: "translate(0px,0px) scale(1)", opacity: 1, filter: "brightness(1)", z: 5 },
      A: { transform: "translate(18px,-11px) scale(0.92)", opacity: 1, filter: "brightness(0.72)", z: 3 },
      B: { transform: "translate(36px,-22px) scale(0.84)", opacity: 1, filter: "brightness(0.58)", z: 2 },
      C: { transform: "translate(54px,-33px) scale(0.76)", opacity: 1, filter: "brightness(0.45)", z: 1 },
      H: { transform: "translate(66px,-42px) scale(0.7)", opacity: 0, filter: "brightness(0.4)", z: 0 },
    },
    // §5.3 — "al cargar, el documento está delante, la hoja en A..." — the slot each window
    // (by index into M365_WINDOWS) starts in, and reverts to when reduced motion is on.
    startSlots: ["F", "A", "B", "C", "H"],
  },
  taskbar: {
    left: 44,
    top: 170,
    width: 140,
    height: 20,
    bg: "rgba(255, 255, 255, 0.06)",
    border: "rgba(255, 255, 255, 0.1)",
  },
  // §6 — the days ring: a neutral blue, not tied to any one app's own color.
  ring: {
    color: "#7AA7FF",
    track: "rgba(255, 255, 255, 0.14)",
    disc: "rgba(20, 20, 24, 0.94)",
    discShadow: "0 0 18px rgba(122, 167, 255, 0.3)",
  },
  iconColor: "#7AA7FF",
  iconBg: "rgba(255, 255, 255, 0.07)",
} as const;

// "Alta tensión" — Luz's own skin (design reference: LuzTarjetas.dc.html, variant "05 · Alta
// tensión"), the first utility skin, and the first applied by `kind`/catalogId regardless of
// provider (§10's own note: any expense with catalogId "luz" gets it, whatever the company).
// A dusk landscape with two pylons (PowerLines.tsx) and four power lines carrying amber pulses
// behind the days ring. Fixed, precomputed geometry (§5.3/§5.4) — never randomized, so the
// card looks the same every time.
export const TORRES_SKIN = {
  front: "linear-gradient(180deg, #23284A 0%, #3E3561 40%, #8E5455 70%, #D9864C 88%, #E8A15A 100%)",
  veil: "linear-gradient(0deg, rgba(6,6,10,0.55) 0%, rgba(6,6,10,0) 30%)",
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  ground: { d: "M0 180 C 60 172, 120 178, 180 174 S 300 170, 410 176 L410 256 L0 256 Z", fill: "#0C0C13" },
  stars: [
    { cx: 140, cy: 46, r: 0.8, o: 0.7 },
    { cx: 186, cy: 30, r: 0.6, o: 0.5 },
    { cx: 252, cy: 52, r: 0.7, o: 0.6 },
    { cx: 300, cy: 34, r: 0.6, o: 0.45 },
    { cx: 34, cy: 52, r: 0.6, o: 0.4 },
    { cx: 120, cy: 70, r: 0.5, o: 0.35 },
    { cx: 360, cy: 46, r: 0.7, o: 0.4 },
  ],
  // §5.3 — the big (left) and small (further back) pylon, generated by the same `towerPath`
  // function at two sizes.
  towers: [
    { x: 78, base: 178, h: 124, stroke: 1.7 },
    { x: 222, base: 175, h: 78, stroke: 1.2 },
  ] as { x: number; base: number; h: number; stroke: number }[],
  towerColor: "#0A0A11",
  cable: { color: "rgba(8,8,14,0.85)", width: 0.9 },
  // §5.5 — four pulses, each riding a different cable at its own speed/offset so they never
  // line up and the scene never visibly repeats on a short cycle.
  pulses: [
    { cable: 1, duration: 3.4, delay: 0 },
    { cable: 0, duration: 3.7, delay: -1.3 },
    { cable: 3, duration: 4.0, delay: -2.2 },
    { cable: 2, duration: 4.3, delay: -0.6 },
  ] as { cable: number; duration: number; delay: number }[],
  pulse: {
    color: "#FFE6A8",
    glow: "0 0 6px 2px rgba(255,205,110,0.9), 0 0 14px 4px rgba(245,180,55,0.45)",
    size: 6,
  },
  // §6 — the days ring: amber progress, opaque enough to hide the cables/pulses passing
  // behind it.
  ring: {
    color: "#F5B437",
    track: "rgba(255, 255, 255, 0.2)",
    disc: "rgba(20, 18, 30, 0.9)",
    discShadow: "0 0 18px rgba(245, 180, 55, 0.35)",
  },
  textShadow: "0 1px 3px rgba(0, 0, 0, 0.55)",
  iconColor: "#F5B437",
  iconBg: "rgba(255, 255, 255, 0.08)",
  iconBorder: "rgba(255, 255, 255, 0.16)",
} as const;

// §5.3/§10 — the router's four panel LEDs, left to right. "hit" (Fibra) flashes each time a
// destello arrives (FiberRouter.module.css's `fogonazo` keyframe); "traffic" ones blink their
// own ragged cycle (`trafico`), each at a different duration/offset so the three never go dark
// together.
export const ROUTER_LEDS = [
  { label: "Fibra", kind: "hit" },
  { label: "Internet", kind: "traffic", seconds: 1.3, delay: -0.4 },
  { label: "Wi‑Fi", kind: "traffic", seconds: 1.9, delay: -0.8 },
  { label: "LAN", kind: "traffic", seconds: 2.6, delay: -1.2 },
] as const;

// "Fibra al router" — Fibra y móvil's own skin (design reference: FibraMovilTarjetas.dc.html,
// variant "05 · Fibra al router"), the second utility skin, also applied by catalogId
// regardless of provider (§10's own note). A yellow fiber cable plugs into a generic white
// router (FiberRouter.tsx): destellos travel the cable and flash the "Fibra" LED on arrival,
// while three wifi arcs light up from the inside out above it. No logos, no operator name —
// the router is deliberately generic (§1's own note).
export const ROUTER_SKIN = {
  front: [
    "radial-gradient(60% 80% at 50% 60%, rgba(200,80,200,0.2) 0%, rgba(200,80,200,0) 70%)",
    "linear-gradient(135deg, #160D1A 0%, #07050A 100%)",
  ].join(", "),
  backOverlay: "linear-gradient(180deg, rgba(0,0,0,0.12), rgba(0,0,0,0.28))",
  // §5.1 — the cable's own path, reused both for the stroke and for the destellos' `offset-path`.
  cable: { d: "M-12 172 C 30 172, 58 146, 84 146", color: "#F2C230", width: 4, shine: "rgba(255,255,255,0.35)" },
  connector: { x: 95, y: 139, w: 20, h: 14, color: "#3FAF55", boot: "#256B35" },
  // §5.3 — the router body, its boca (where the connector plugs in), panel, and feet.
  router: {
    left: 114,
    top: 122,
    width: 156,
    height: 50,
    body: "linear-gradient(180deg, #F4F4F6 0%, #D9D9DF 100%)",
    panel: "linear-gradient(180deg, #2C2933 0%, #1B1920 100%)",
    led: "#49E28A",
    ledGlow: "rgba(73,226,138,0.9)",
    feet: [130, 238],
  },
  // §5.2 — three quarter-circle wifi arcs, lighting up small-to-large (inside out).
  wifi: { cx: 193, cy: 116, radii: [10, 20, 30] as const, color: "#FFFFFF", width: 2.4, seconds: 2.4, step: 0.28 },
  // §5.4 — two destellos, 1.1s apart (half the duration), so one arrives at the connector every
  // 1.1s — exactly the Fibra LED's own `fogonazo` cycle (lib/cardSkins.ts § ROUTER_LEDS' own
  // comment). Keep the two in sync if either duration changes.
  pulses: { count: 2, seconds: 2.2, glow: "#FF7BF0" },
  leds: ROUTER_LEDS,
  // §6 — the days ring: a lighter magenta than the catalog's own #C850C8, so the progress arc
  // still reads clearly against the dark disc.
  ring: {
    color: "#D466D4",
    track: "rgba(255, 255, 255, 0.14)",
    disc: "rgba(16, 9, 20, 0.94)",
    discShadow: "0 0 18px rgba(200, 80, 200, 0.4)",
  },
  textShadow: "0 1px 3px rgba(0, 0, 0, 0.55)",
  iconColor: "#C850C8",
  iconBg: "rgba(255, 255, 255, 0.06)",
} as const;

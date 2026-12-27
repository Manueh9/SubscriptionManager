# Subscription Manager — Frontend

React + Vite + TypeScript, plain CSS and GSAP. No Tailwind, no CSS-in-JS.

## Scripts

- `npm run dev` — dev server (expects the backend running locally, default `http://localhost:5166`, see `src/api/client.ts`)
- `npm run build` — type-check (`tsc -b`) and production build
- `npm run lint` — Oxlint
- `npm run preview` — preview the production build

## Layout

- `src/api/` — typed client for the backend's REST API (see `docs/Api/Api.es.md`)
- `src/routes/` — one component per screen (spec section 12)
- `src/styles/` — design tokens, self-hosted fonts, global reset

Fonts (Fraunces, Geist) are self-hosted via npm packages, not a Google Fonts `<link>` — the app must make no outbound network requests (spec section 14).

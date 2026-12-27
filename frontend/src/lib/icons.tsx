// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { ReactNode } from "react";

// Dashboard.es.md § 4.7: "trazo de 1,8px, estilo lineal" — minimal, hand-drawn line icons (no
// third-party icon set), one per value RecurringExpense.ValidIcons actually allows
// (Domain/Entities/RecurringExpense.cs). Deliberately simple geometry over visual polish,
// consistent with having no way to check how any of this renders in a real browser here.
export type IconName =
  | "play"
  | "music"
  | "cloud"
  | "box"
  | "terminal"
  | "code"
  | "book"
  | "bolt"
  | "flame"
  | "drop"
  | "wifi"
  | "phone"
  | "home"
  | "car"
  | "shield"
  | "heart"
  | "paw"
  | "building"
  | "landmark"
  | "gym"
  | "school"
  | "bank"
  | "key"
  | "receipt";

interface ServiceIconProps {
  name: IconName;
  size?: number;
  className?: string;
}

const PATHS: Record<IconName, ReactNode> = {
  play: <path d="M8 5l11 7-11 7z" />,
  music: (
    <>
      <circle cx="7" cy="18" r="3" />
      <circle cx="17" cy="16" r="3" />
      <path d="M10 18V5l10-2v13" />
    </>
  ),
  cloud: <path d="M7 18a4.5 4.5 0 0 1-.5-9 5.5 5.5 0 0 1 10.8-1.4A4 4 0 0 1 17 18z" />,
  box: (
    <>
      <path d="M4 7.5 12 4l8 3.5-8 3.5-8-3.5z" />
      <path d="M4 7.5v9L12 20l8-3.5v-9" />
      <path d="M12 11v9" />
    </>
  ),
  terminal: (
    <>
      <rect x="3" y="4" width="18" height="16" rx="2" />
      <path d="M7 9l4 3-4 3M13 15h4" />
    </>
  ),
  code: <path d="M9 7l-5 5 5 5M15 7l5 5-5 5" />,
  book: (
    <>
      <path d="M4 5.5A2.5 2.5 0 0 1 6.5 3H20v16H6.5A2.5 2.5 0 0 0 4 21.5z" />
      <path d="M4 5.5v16" />
    </>
  ),
  bolt: <path d="M13 3 5 14h6l-1 7 8-11h-6z" />,
  flame: <path d="M12 3c1 3-3 4-3 8a3 3 0 0 0 6 0c0-1-.5-1.5-1-2 1 0 3 1.5 3 5a5 5 0 0 1-10 0c0-5 4-6 5-11z" />,
  drop: <path d="M12 3s6 7 6 11.5a6 6 0 0 1-12 0C6 10 12 3 12 3z" />,
  wifi: (
    <>
      <path d="M3 8.5a15 15 0 0 1 18 0" />
      <path d="M6.5 12a10 10 0 0 1 11 0" />
      <path d="M10 15.5a5 5 0 0 1 4 0" />
      <circle cx="12" cy="19" r="1" fill="currentColor" stroke="none" />
    </>
  ),
  phone: <rect x="7" y="2.5" width="10" height="19" rx="2" />,
  home: <path d="M4 11.5 12 4l8 7.5V20H4z" />,
  car: (
    <>
      <path d="M4 16V12l2.5-5h11L20 12v4" />
      <path d="M4 16h16M6.5 16v2.5M17.5 16v2.5" />
      <circle cx="7.5" cy="14" r="1.2" fill="currentColor" stroke="none" />
      <circle cx="16.5" cy="14" r="1.2" fill="currentColor" stroke="none" />
    </>
  ),
  shield: <path d="M12 3 5 6v5.5c0 4.5 3 7.5 7 9.5 4-2 7-5 7-9.5V6z" />,
  heart: <path d="M12 20S4 14.5 4 9a4.5 4.5 0 0 1 8-2.8A4.5 4.5 0 0 1 20 9c0 5.5-8 11-8 11z" />,
  paw: (
    <>
      <ellipse cx="12" cy="16" rx="4.5" ry="3.5" />
      <circle cx="6.5" cy="9" r="1.6" />
      <circle cx="11" cy="6.5" r="1.6" />
      <circle cx="16" cy="6.5" r="1.6" />
      <circle cx="19.5" cy="10.5" r="1.6" />
    </>
  ),
  building: (
    <>
      <rect x="5" y="3.5" width="14" height="17" />
      <path d="M9 7h2M13 7h2M9 11h2M13 11h2M9 15h2M13 15h2" />
    </>
  ),
  landmark: (
    <>
      <path d="M4 10 12 4l8 6" />
      <path d="M5 10v9M9.5 10v9M14.5 10v9M19 10v9M3.5 19h17" />
    </>
  ),
  gym: (
    <>
      <path d="M3 12h2M19 12h2M6 9v6M18 9v6" />
      <path d="M6 12h12" />
      <path d="M9 7v10M15 7v10" />
    </>
  ),
  school: (
    <>
      <path d="M2 8 12 4l10 4-10 4z" />
      <path d="M6 10.5V16c0 1.5 2.7 2.5 6 2.5s6-1 6-2.5v-5.5" />
      <path d="M21 9v6" />
    </>
  ),
  bank: (
    <>
      <path d="M3 10 12 4l9 6" />
      <path d="M4.5 10v8.5M9 10v8.5M15 10v8.5M19.5 10v8.5" />
      <path d="M3 20.5h18" />
    </>
  ),
  key: (
    <>
      <circle cx="7.5" cy="14.5" r="3.5" />
      <path d="M10 12l8-8M15 7l2 2M18 4l2 2" />
    </>
  ),
  receipt: (
    <>
      <path d="M6 3h12v18l-2.5-1.5L13 21l-2.5-1.5L8 21l-2-1.5z" />
      <path d="M9 8h6M9 12h6" />
    </>
  ),
};

export default function ServiceIcon({ name, size = 22, className }: ServiceIconProps) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth={1.8}
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className}
      aria-hidden="true"
    >
      {PATHS[name]}
    </svg>
  );
}

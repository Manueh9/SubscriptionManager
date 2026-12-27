// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { NoticeUnit, UpcomingEvent } from "../api/types";
import { formatCurrency, formatDayMonth } from "./format";

const NOTICE_UNIT_FORMS: Record<NoticeUnit, [string, string]> = {
  Day: ["día", "días"],
  Week: ["semana", "semanas"],
  Month: ["mes", "meses"],
};

// Exported for Detail's deadline panel (mini-fase C): it needs this same plural form against
// the expense's own NoticeAmount/NoticeUnit, independent of the 90-day window upcomingEvents
// is limited to (spec 5.4's cancellationDeadline has no such horizon).
export function noticeUnitLabel(amount: number, unit: NoticeUnit): string {
  const [singular, plural] = NOTICE_UNIT_FORMS[unit];
  return amount === 1 ? singular : plural;
}

export interface UpcomingEventText {
  title: string;
  detail: string;
}

// Spec 5.5's exact text templates ("Seguro de hogar · fecha límite de baja", "Preaviso de 1
// mes"...) — spec: "las compone el frontend", so this is the one place that does it, reused
// wherever an UpcomingEvent is shown (Resumen's "Lo que vence pronto" now, Detalle's deadline
// panel later).
export function describeUpcomingEvent(event: UpcomingEvent): UpcomingEventText {
  switch (event.type) {
    case "CancellationDeadline": {
      const detail =
        event.noticeAmount != null && event.noticeUnit != null
          ? `Preaviso de ${event.noticeAmount} ${noticeUnitLabel(event.noticeAmount, event.noticeUnit)}`
          : "";
      return { title: `${event.expenseName} · fecha límite de baja`, detail };
    }
    case "PromoEnd": {
      const current = event.currentChargeAmount;
      const detail =
        current == null
          ? ""
          : event.priceAfterPromo != null
            ? `Pasa de ${formatCurrency(current)} a ${formatCurrency(event.priceAfterPromo)} al mes`
            : `Termina la promoción de ${formatCurrency(current)} al mes`;
      return { title: `${event.expenseName} · fin de la promoción`, detail };
    }
    case "TrialEnd": {
      const detail =
        event.firstChargeAfterTrialAmount != null
          ? `Después: ${formatCurrency(event.firstChargeAfterTrialAmount)} al mes`
          : "";
      return { title: `${event.expenseName} · fin de la prueba gratuita`, detail };
    }
    case "CommitmentEnd": {
      const fee = event.earlyCancellationFee;
      const detail =
        fee != null && fee > 0
          ? `Penalización de ${formatCurrency(fee)} si cancelas antes`
          : "Sin penalización desde hoy";
      return { title: `${event.expenseName} · fin de la permanencia`, detail };
    }
  }
}

const BADGE_PREFIX: Record<UpcomingEvent["type"], string> = {
  CancellationDeadline: "Baja hasta",
  PromoEnd: "Promo hasta",
  TrialEnd: "Prueba hasta",
  // Not one of spec 12.3's three listed examples — the fourth event type gets the same
  // treatment by extension, since the card badge has no reason to skip it.
  CommitmentEnd: "Permanencia hasta",
};

// Spec 12.3: "la tarjeta lleva insignia si hay evento próximo" — picks the soonest one when an
// expense somehow has more than one within the horizon.
export function cardBadge(events: UpcomingEvent[]): string | null {
  if (events.length === 0) return null;
  const soonest = events.reduce((a, b) => (a.date <= b.date ? a : b));
  return `${BADGE_PREFIX[soonest.type]} ${formatDayMonth(soonest.date)}`;
}

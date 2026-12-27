// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { NoticeUnit } from "../api/types";

// Spec 4.2's enum label column.
export const NOTICE_UNIT_LABELS: Record<NoticeUnit, string> = {
  Day: "días",
  Week: "semanas",
  Month: "meses",
};

export const ALL_NOTICE_UNITS: NoticeUnit[] = ["Day", "Week", "Month"];

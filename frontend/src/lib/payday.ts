// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

// Spec 4.7's own default extra-pay months — June + December, as an ActiveMonths-style bitmask
// (bit 5 = June, bit 11 = December). Shared by Forecast's first-run PaydaySetup and the
// settings menu's payday editor — both default a brand-new 14-payment setup to these two
// months, without offering a picker for different ones (that's a bigger feature than either
// of those two places needs).
export const JUNE_DECEMBER_EXTRA_PAY_MASK = (1 << 5) | (1 << 11);

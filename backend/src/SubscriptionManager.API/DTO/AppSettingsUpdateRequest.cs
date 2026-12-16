// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

// No IsDemo — AppSettings.UpdateSettings doesn't take it either; enabling/disabling demo
// mode is Phase 7's concern, not a plain settings edit.
public record AppSettingsUpdateRequest(
    int? PaydayDay,
    int PaymentsPerYear,
    int ExtraPayMonths,
    int ReminderDaysBefore,
    int ReminderHour);

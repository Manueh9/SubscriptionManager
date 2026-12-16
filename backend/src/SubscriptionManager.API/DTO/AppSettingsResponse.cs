// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

public record AppSettingsResponse(
    int? PaydayDay,
    int PaymentsPerYear,
    int ExtraPayMonths,
    int ReminderDaysBefore,
    int ReminderHour,
    bool IsDemo);

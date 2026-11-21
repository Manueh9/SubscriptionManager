// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.ComponentModel.DataAnnotations;
using SubscriptionManager.API.Domain.Enum;

namespace SubscriptionManager.API.DTO;

public record ChangeStatusRequest(
    [EnumDataType(typeof(SubscriptionStatus), ErrorMessage = "El estado indicado no es válido.")] SubscriptionStatus NewStatus);

// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

namespace SubscriptionManager.API.DTO;

/// <summary>
/// Spec 9.8: an existing `Fixed` expense whose most recently imported charge doesn't match
/// its current <c>Amount</c>. Flagged here only — "la interfaz pregunta '¿Actualizar el
/// precio a X €?' y, si el usuario acepta, se hace el PUT normal, que crea el registro en
/// PriceHistory". The commit endpoint never changes the price itself.
/// </summary>
public sealed record PriceChangeCandidateResponse(int ExpenseId, decimal CurrentAmount, decimal NewAmount);

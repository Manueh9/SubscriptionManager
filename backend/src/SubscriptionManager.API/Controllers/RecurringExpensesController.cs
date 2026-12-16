// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Controllers;

/// <summary>
/// Manages recurring expenses (spec 7.1). The calculated fields from the spec's example
/// (nextChargeDate, cycleProgress, cancellationDeadline, priceChange, totalPaid,
/// upcomingEvents...) aren't here yet — they need Phase 2's calendar engine.
/// </summary>
[ApiController]
[Route("api/expenses")]
public class RecurringExpensesController(SubscriptionManagerDbContext dbContext) : ControllerBase
{
    #region Get All

    /// <summary>
    /// Lists recurring expenses, optionally filtered by status.
    /// </summary>
    /// <param name="status">"active" (default), "paused", "cancelled" or "all".</param>
    /// <returns>200 with the list, or 400 if <paramref name="status"/> isn't one of those.</returns>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<RecurringExpenseResponse>>> Get([FromQuery] string status = "active")
    {
        var query = dbContext.RecurringExpenses.AsNoTracking().AsQueryable();

        if (!string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse<ExpenseStatus>(status, ignoreCase: true, out var parsedStatus))
            {
                return BadRequest($"El estado '{status}' no es válido.");
            }

            query = query.Where(expense => expense.Status == parsedStatus);
        }

        var expenses = await query.OrderBy(expense => expense.Name).ToListAsync();

        return Ok(expenses.Select(ToResponse));
    }

    #endregion

    #region Get By Id

    /// <summary>
    /// Gets a single expense's detail, with its last 24 charges and its full price history.
    /// </summary>
    /// <param name="id">Expense id.</param>
    /// <returns>200 with the detail, or 404 if it doesn't exist.</returns>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<RecurringExpenseDetailResponse>> GetById(int id)
    {
        var expense = await dbContext.RecurringExpenses.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);

        if (expense is null)
        {
            return NotFound();
        }

        var charges = await dbContext.ChargeRecords
            .AsNoTracking()
            .Where(charge => charge.RecurringExpenseId == id)
            .OrderByDescending(charge => charge.Date)
            .Take(24)
            .Select(charge => new ChargeRecordResponse(
                charge.Id, charge.RecurringExpenseId, charge.Date, charge.Amount, charge.Source, charge.BankConcept, charge.IsDemo, charge.CreatedAt))
            .ToListAsync();

        var priceHistory = await dbContext.PriceHistories
            .AsNoTracking()
            .Where(history => history.RecurringExpenseId == id)
            .OrderByDescending(history => history.ChangedAt)
            .Select(history => new PriceHistoryResponse(history.Id, history.RecurringExpenseId, history.OldPrice, history.NewPrice, history.ChangedAt))
            .ToListAsync();

        return Ok(ToDetailResponse(expense, charges, priceHistory));
    }

    #endregion

    #region Create

    /// <summary>
    /// Creates a recurring expense.
    /// </summary>
    /// <param name="request">Expense data.</param>
    /// <returns>201 with the created expense, or 400 if a domain rule rejects it.</returns>
    [HttpPost]
    public async Task<ActionResult<RecurringExpenseResponse>> Create(RecurringExpenseCreateRequest request)
    {
        var expense = new RecurringExpense(
            name: request.Name,
            kind: request.Kind,
            description: request.Description,
            intervalCount: request.IntervalCount,
            intervalUnit: request.IntervalUnit,
            anchorDate: request.AnchorDate,
            activeMonths: request.ActiveMonths,
            startDate: request.StartDate,
            endDate: request.EndDate,
            amountMode: request.AmountMode,
            amount: request.Amount,
            amountMin: request.AmountMin,
            amountMax: request.AmountMax,
            commitmentEndDate: request.CommitmentEndDate,
            earlyCancellationFee: request.EarlyCancellationFee,
            promoEndDate: request.PromoEndDate,
            priceAfterPromo: request.PriceAfterPromo,
            trialEndDate: request.TrialEndDate,
            noticeAmount: request.NoticeAmount,
            noticeUnit: request.NoticeUnit,
            remindBeforeDeadline: request.RemindBeforeDeadline,
            accentColor: request.AccentColor,
            icon: request.Icon,
            catalogId: request.CatalogId);

        dbContext.RecurringExpenses.Add(expense);
        await dbContext.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = expense.Id }, ToResponse(expense));
    }

    #endregion

    #region Update

    /// <summary>
    /// Updates an expense's details. If it's Fixed and the amount changed, records a
    /// PriceHistory entry (spec 7.1) — changing the amount is the only thing this doesn't
    /// hand off to <see cref="RecurringExpense.UpdateDetails"/>; everything else, including
    /// the status, goes through it (or its own dedicated endpoint, for the status).
    /// </summary>
    /// <param name="id">Expense id.</param>
    /// <param name="request">The expense's full new details.</param>
    /// <returns>200 with the updated expense, 404 if it doesn't exist, or 400 if a domain rule rejects it.</returns>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<RecurringExpenseResponse>> Update(int id, RecurringExpenseUpdateRequest request)
    {
        var expense = await dbContext.RecurringExpenses.FindAsync(id);

        if (expense is null)
        {
            return NotFound();
        }

        if (expense.AmountMode == AmountMode.Fixed && request.Amount != expense.Amount)
        {
            if (request.Amount is null)
            {
                return BadRequest("No se puede quitar el importe de un gasto de importe fijo.");
            }

            var priceHistory = expense.ChangeAmount(request.Amount.Value);

            if (priceHistory is not null)
            {
                dbContext.PriceHistories.Add(priceHistory);
            }
        }

        expense.UpdateDetails(
            name: request.Name,
            kind: request.Kind,
            description: request.Description,
            intervalCount: request.IntervalCount,
            intervalUnit: request.IntervalUnit,
            anchorDate: request.AnchorDate,
            activeMonths: request.ActiveMonths,
            startDate: request.StartDate,
            endDate: request.EndDate,
            commitmentEndDate: request.CommitmentEndDate,
            earlyCancellationFee: request.EarlyCancellationFee,
            promoEndDate: request.PromoEndDate,
            priceAfterPromo: request.PriceAfterPromo,
            trialEndDate: request.TrialEndDate,
            noticeAmount: request.NoticeAmount,
            noticeUnit: request.NoticeUnit,
            remindBeforeCharge: request.RemindBeforeCharge,
            remindBeforeDeadline: request.RemindBeforeDeadline,
            accentColor: request.AccentColor,
            icon: request.Icon,
            catalogId: request.CatalogId);

        await dbContext.SaveChangesAsync();

        return Ok(ToResponse(expense));
    }

    #endregion

    #region Change Status

    /// <summary>
    /// Changes an expense's status.
    /// </summary>
    /// <param name="id">Expense id.</param>
    /// <param name="request">The new status.</param>
    /// <returns>200 with the updated expense, 404 if it doesn't exist, or 400 if the status is unchanged.</returns>
    [HttpPost("{id:int}/status")]
    public async Task<ActionResult<RecurringExpenseResponse>> ChangeStatus(int id, ChangeExpenseStatusRequest request)
    {
        var expense = await dbContext.RecurringExpenses.FindAsync(id);

        if (expense is null)
        {
            return NotFound();
        }

        expense.ChangeStatus(request.Status);
        await dbContext.SaveChangesAsync();

        return Ok(ToResponse(expense));
    }

    #endregion

    #region Charges

    /// <summary>
    /// Registers a manual charge for an expense.
    /// </summary>
    /// <param name="id">Expense id.</param>
    /// <param name="request">The charge's date and amount.</param>
    /// <returns>201 with the created charge, 404 if the expense doesn't exist, or 400 if the amount isn't positive.</returns>
    [HttpPost("{id:int}/charges")]
    public async Task<ActionResult<ChargeRecordResponse>> RegisterCharge(int id, RegisterChargeRequest request)
    {
        var expense = await dbContext.RecurringExpenses.FindAsync(id);

        if (expense is null)
        {
            return NotFound();
        }

        var charge = new ChargeRecord(expense, request.Date, request.Amount, ChargeSource.Manual);

        dbContext.ChargeRecords.Add(charge);
        await dbContext.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = expense.Id }, ToChargeResponse(charge));
    }

    /// <summary>
    /// Deletes a charge.
    /// </summary>
    /// <param name="id">Expense id.</param>
    /// <param name="chargeId">Charge id.</param>
    /// <returns>204, or 404 if the expense or the charge (under that expense) doesn't exist.</returns>
    [HttpDelete("{id:int}/charges/{chargeId:int}")]
    public async Task<IActionResult> DeleteCharge(int id, int chargeId)
    {
        var charge = await dbContext.ChargeRecords.FirstOrDefaultAsync(charge => charge.Id == chargeId && charge.RecurringExpenseId == id);

        if (charge is null)
        {
            return NotFound();
        }

        dbContext.ChargeRecords.Remove(charge);
        await dbContext.SaveChangesAsync();

        return NoContent();
    }

    #endregion

    #region Delete

    /// <summary>
    /// Deletes an expense, along with its charges and price history (both cascade).
    /// </summary>
    /// <param name="id">Expense id.</param>
    /// <returns>204, or 404 if it doesn't exist.</returns>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var expense = await dbContext.RecurringExpenses.FindAsync(id);

        if (expense is null)
        {
            return NotFound();
        }

        dbContext.RecurringExpenses.Remove(expense);
        await dbContext.SaveChangesAsync();

        return NoContent();
    }

    #endregion

    private static ChargeRecordResponse ToChargeResponse(ChargeRecord charge) => new(
        charge.Id, charge.RecurringExpenseId, charge.Date, charge.Amount, charge.Source, charge.BankConcept, charge.IsDemo, charge.CreatedAt);

    private static RecurringExpenseResponse ToResponse(RecurringExpense expense) => new(
        expense.Id, expense.Name, expense.Description, expense.Kind, expense.Status,
        expense.IntervalCount, expense.IntervalUnit, expense.AnchorDate, expense.ActiveMonths, expense.StartDate, expense.EndDate,
        expense.AmountMode, expense.Amount, expense.AmountMin, expense.AmountMax,
        expense.CommitmentEndDate, expense.EarlyCancellationFee, expense.PromoEndDate, expense.PriceAfterPromo, expense.TrialEndDate,
        expense.NoticeAmount, expense.NoticeUnit, expense.RemindBeforeCharge, expense.RemindBeforeDeadline,
        expense.AccentColor, expense.Icon, expense.CatalogId, expense.IsDemo,
        expense.CreatedAt, expense.UpdatedAt, expense.IsIncomplete, expense.MissingFields);

    private static RecurringExpenseDetailResponse ToDetailResponse(
        RecurringExpense expense, IReadOnlyList<ChargeRecordResponse> charges, IReadOnlyList<PriceHistoryResponse> priceHistory) => new(
        expense.Id, expense.Name, expense.Description, expense.Kind, expense.Status,
        expense.IntervalCount, expense.IntervalUnit, expense.AnchorDate, expense.ActiveMonths, expense.StartDate, expense.EndDate,
        expense.AmountMode, expense.Amount, expense.AmountMin, expense.AmountMax,
        expense.CommitmentEndDate, expense.EarlyCancellationFee, expense.PromoEndDate, expense.PriceAfterPromo, expense.TrialEndDate,
        expense.NoticeAmount, expense.NoticeUnit, expense.RemindBeforeCharge, expense.RemindBeforeDeadline,
        expense.AccentColor, expense.Icon, expense.CatalogId, expense.IsDemo,
        expense.CreatedAt, expense.UpdatedAt, expense.IsIncomplete, expense.MissingFields,
        charges, priceHistory);
}

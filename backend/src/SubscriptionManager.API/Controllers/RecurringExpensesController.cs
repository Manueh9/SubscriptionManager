// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SubscriptionManager.API.Calculation;
using SubscriptionManager.API.Calendar;
using SubscriptionManager.API.Catalog;
using SubscriptionManager.API.DTO;
using SubscriptionManager.API.Domain.Entities;
using SubscriptionManager.API.Domain.Enum;
using SubscriptionManager.API.Infrastructure.Persistence;

namespace SubscriptionManager.API.Controllers;

/// <summary>
/// Manages recurring expenses (spec 7.1), including the calculated fields from Phase 2's
/// calendar engine (nextChargeDate, cycleProgress, cancellationDeadline, priceChange,
/// totalPaid, upcomingEvents...) on every response.
/// </summary>
[ApiController]
[Route("api/expenses")]
public class RecurringExpensesController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider, CatalogService catalogService) : ControllerBase
{
    private DateOnly Today => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    #region Get All

    /// <summary>
    /// Lists recurring expenses, optionally filtered by status. Ordered by nextChargeDate
    /// (spec 7.1), with the ones that don't have one (Paused/Cancelled/incomplete) last.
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

        var expenses = await query.ToListAsync();
        var expenseIds = expenses.Select(expense => expense.Id).ToList();

        var chargesByExpense = (await dbContext.ChargeRecords.AsNoTracking()
            .Where(charge => expenseIds.Contains(charge.RecurringExpenseId))
            .ToListAsync())
            .ToLookup(charge => charge.RecurringExpenseId);

        var priceHistoryByExpense = (await dbContext.PriceHistories.AsNoTracking()
            .Where(history => expenseIds.Contains(history.RecurringExpenseId))
            .ToListAsync())
            .ToLookup(history => history.RecurringExpenseId);

        var today = Today;
        var responses = expenses
            .Select(expense => ToResponse(
                expense, today, chargesByExpense[expense.Id].ToList(), priceHistoryByExpense[expense.Id].ToList()))
            .OrderBy(response => response.NextChargeDate is null)
            .ThenBy(response => response.NextChargeDate)
            .ToList();

        return Ok(responses);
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

        // The full lists, not just the last 24 — ExpenseCostCalculator/ExpensePriceInfoCalculator
        // (totalPaid, priceChange, the Variable-mode average...) need every charge/price change
        // that ever happened, not only the ones the "charges" field below shows for display.
        var allCharges = await dbContext.ChargeRecords.AsNoTracking().Where(charge => charge.RecurringExpenseId == id).ToListAsync();
        var priceHistory = await dbContext.PriceHistories.AsNoTracking().Where(history => history.RecurringExpenseId == id).ToListAsync();

        var charges = allCharges
            .OrderByDescending(charge => charge.Date)
            .ThenByDescending(charge => charge.Id)
            .Take(24)
            .Select(ToChargeResponse)
            .ToList();

        var priceHistoryResponses = priceHistory
            .OrderByDescending(history => history.ChangedAt)
            .Select(ToPriceHistoryResponse)
            .ToList();

        return Ok(ToDetailResponse(expense, Today, allCharges, priceHistory, charges, priceHistoryResponses));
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
        // Spec 11.4: "mientras dure la demo, todo lo que cree el usuario se marca tambien IsDemo".
        var isDemo = await dbContext.IsDemoActiveAsync();
        var expense = NewExpenseFrom(request, CatalogItemFor(request.CatalogId), isDemo);

        dbContext.RecurringExpenses.Add(expense);
        await dbContext.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = expense.Id }, ToResponse(expense, Today, [], []));
    }

    #endregion

    #region Preview

    /// <summary>
    /// Computes the calculated fields for the given (not-yet-saved) expense data — the
    /// form's "this is how it'll look" preview. Same body as <see cref="Create"/>, nothing
    /// is persisted.
    /// </summary>
    /// <param name="request">Expense data.</param>
    /// <returns>200 with the calculated fields, or 400 if a domain rule rejects it.</returns>
    [HttpPost("preview")]
    public ActionResult<RecurringExpenseResponse> Preview(RecurringExpenseCreateRequest request)
    {
        var expense = NewExpenseFrom(request, CatalogItemFor(request.CatalogId));

        return Ok(ToResponse(expense, Today, [], []));
    }

    private CatalogItem? CatalogItemFor(string? catalogId) => catalogId is null ? null : catalogService.FindById(catalogId);

    // Spec 10.4: when catalogId names a real item, whatever the request didn't send for
    // these fields comes from the catalog instead — falling back to the exact same literal
    // defaults as before (Subscription/1/Month/Fixed/null) once neither has an answer, so a
    // request with no catalogId behaves exactly as it always did. An unrecognized catalogId
    // (CatalogItemFor returns null) is treated the same as no catalogId at all — spec 10.4
    // doesn't say to reject it, and the id is still stored on the expense either way.
    private static RecurringExpense NewExpenseFrom(RecurringExpenseCreateRequest request, CatalogItem? catalogItem, bool isDemo = false) => new(
        name: request.Name ?? catalogItem?.Name ?? "",
        kind: request.Kind ?? catalogItem?.Kind ?? ExpenseKind.Subscription,
        description: request.Description,
        intervalCount: request.IntervalCount ?? catalogItem?.IntervalCount ?? 1,
        intervalUnit: request.IntervalUnit ?? catalogItem?.IntervalUnit ?? IntervalUnit.Month,
        anchorDate: request.AnchorDate,
        activeMonths: request.ActiveMonths ?? catalogItem?.ActiveMonths,
        startDate: request.StartDate,
        endDate: request.EndDate,
        amountMode: request.AmountMode ?? catalogItem?.AmountMode ?? AmountMode.Fixed,
        amount: request.Amount,
        amountMin: request.AmountMin,
        amountMax: request.AmountMax,
        commitmentEndDate: request.CommitmentEndDate,
        earlyCancellationFee: request.EarlyCancellationFee,
        promoEndDate: request.PromoEndDate,
        priceAfterPromo: request.PriceAfterPromo,
        trialEndDate: request.TrialEndDate,
        noticeAmount: request.NoticeAmount ?? catalogItem?.Notice?.Amount,
        noticeUnit: request.NoticeUnit ?? catalogItem?.Notice?.Unit,
        remindBeforeDeadline: request.RemindBeforeDeadline,
        accentColor: request.AccentColor ?? catalogItem?.AccentColor,
        icon: request.Icon ?? catalogItem?.Icon,
        catalogId: request.CatalogId,
        isDemo: isDemo);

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

        return Ok(await BuildResponseAsync(expense));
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

        return Ok(await BuildResponseAsync(expense));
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

        // Spec 11.4: "mientras dure la demo, todo lo que cree el usuario se marca tambien IsDemo".
        var isDemo = await dbContext.IsDemoActiveAsync();
        var charge = new ChargeRecord(expense, request.Date, request.Amount, ChargeSource.Manual, isDemo: isDemo);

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

    #region Calendar

    /// <summary>
    /// Spec 11.3/7.4 — this expense's own .ics calendar: its cancellation deadline, the end of
    /// any promo/trial/commitment period, and its charges for the next 12 months.
    /// </summary>
    /// <param name="id">Expense id.</param>
    /// <returns>A downloadable .ics file, or 404 if the expense doesn't exist.</returns>
    [HttpGet("{id:int}/calendar.ics")]
    public async Task<ActionResult> GetCalendar(int id)
    {
        var expense = await dbContext.RecurringExpenses.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);

        if (expense is null)
        {
            return NotFound();
        }

        var chargesByExpense = (await dbContext.ChargeRecords.AsNoTracking()
            .Where(charge => charge.RecurringExpenseId == id)
            .ToListAsync())
            .ToLookup(charge => charge.RecurringExpenseId);

        var settings = await dbContext.AppSettings.AsNoTracking().FirstOrDefaultAsync() ?? new AppSettings();
        var now = timeProvider.GetUtcNow();

        var ics = IcsCalendarBuilder.Build([expense], chargesByExpense, DateOnly.FromDateTime(now.UtcDateTime), settings.ReminderDaysBefore, settings.ReminderHour, now);

        return File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", "subscription-manager.ics");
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

    // Used after Update/ChangeStatus, where the expense might already have real charges/price
    // history (unlike a brand-new Create) that the response's calculated fields need.
    private async Task<RecurringExpenseResponse> BuildResponseAsync(RecurringExpense expense)
    {
        var charges = await dbContext.ChargeRecords.AsNoTracking().Where(charge => charge.RecurringExpenseId == expense.Id).ToListAsync();
        var priceHistory = await dbContext.PriceHistories.AsNoTracking().Where(history => history.RecurringExpenseId == expense.Id).ToListAsync();

        return ToResponse(expense, Today, charges, priceHistory);
    }

    private static ChargeRecordResponse ToChargeResponse(ChargeRecord charge) => new(
        charge.Id, charge.RecurringExpenseId, charge.Date, charge.Amount, charge.Source, charge.BankConcept, charge.IsDemo, charge.CreatedAt);

    private static PriceHistoryResponse ToPriceHistoryResponse(PriceHistory history) => new(
        history.Id, history.RecurringExpenseId, history.OldPrice, history.NewPrice, history.ChangedAt);

    // Every calculator this controller needs, run once and shared by ToResponse/ToDetailResponse
    // below — so a detail request doesn't run the same 5 calculations twice (once "for real",
    // once again because the response happens to also carry charges/priceHistory as lists).
    private readonly record struct CalculatedFields(
        ChargeCycle? Cycle,
        ExpenseCost Cost,
        CancellationDeadline? Deadline,
        ExpensePriceInfo PriceInfo,
        IReadOnlyList<UpcomingEvent> Events,
        bool InTrial);

    private static CalculatedFields Calculate(
        RecurringExpense expense, DateOnly today, IReadOnlyList<ChargeRecord> charges, IReadOnlyList<PriceHistory> priceHistory) => new(
        ChargeCycleCalculator.Calculate(expense, today),
        ExpenseCostCalculator.Calculate(expense, today, charges),
        CancellationDeadlineCalculator.Calculate(expense, today),
        ExpensePriceInfoCalculator.Calculate(expense, today, charges, priceHistory),
        UpcomingEventCalculator.Calculate(expense, today, charges),
        expense.TrialEndDate is { } trialEnd && trialEnd > today);

    private static RecurringExpenseResponse ToResponse(
        RecurringExpense expense, DateOnly today, IReadOnlyList<ChargeRecord> charges, IReadOnlyList<PriceHistory> priceHistory)
    {
        var fields = Calculate(expense, today, charges, priceHistory);

        return new RecurringExpenseResponse
        {
            Id = expense.Id,
            Name = expense.Name,
            Description = expense.Description,
            Kind = expense.Kind,
            Status = expense.Status,
            IntervalCount = expense.IntervalCount,
            IntervalUnit = expense.IntervalUnit,
            AnchorDate = expense.AnchorDate,
            ActiveMonths = expense.ActiveMonths,
            StartDate = expense.StartDate,
            EndDate = expense.EndDate,
            AmountMode = expense.AmountMode,
            Amount = expense.Amount,
            AmountMin = expense.AmountMin,
            AmountMax = expense.AmountMax,
            CommitmentEndDate = expense.CommitmentEndDate,
            EarlyCancellationFee = expense.EarlyCancellationFee,
            PromoEndDate = expense.PromoEndDate,
            PriceAfterPromo = expense.PriceAfterPromo,
            TrialEndDate = expense.TrialEndDate,
            NoticeAmount = expense.NoticeAmount,
            NoticeUnit = expense.NoticeUnit,
            RemindBeforeCharge = expense.RemindBeforeCharge,
            RemindBeforeDeadline = expense.RemindBeforeDeadline,
            AccentColor = expense.AccentColor,
            Icon = expense.Icon,
            CatalogId = expense.CatalogId,
            IsDemo = expense.IsDemo,
            CreatedAt = expense.CreatedAt,
            UpdatedAt = expense.UpdatedAt,
            IsIncomplete = expense.IsIncomplete,
            MissingFields = expense.MissingFields,
            NextChargeDate = fields.Cycle?.NextChargeDate,
            PreviousChargeDate = fields.Cycle?.PreviousChargeDate,
            DaysUntilNextCharge = fields.Cycle?.DaysUntilNextCharge,
            CycleDays = fields.Cycle?.CycleDays,
            CycleProgress = fields.Cycle is null ? null : ApiRounding.Round2(fields.Cycle.CycleProgress),
            NextChargeAmount = ApiRounding.Round2(fields.Cost.CurrentChargeAmount),
            IsEstimate = fields.Cost.IsEstimate,
            ChargesPerYear = ApiRounding.Round2(fields.Cost.ChargesPerYear),
            AnnualCost = ApiRounding.Round2(fields.Cost.AnnualCost),
            MonthlyEquivalent = ApiRounding.Round2(fields.Cost.MonthlyEquivalent),
            CancellationDeadline = fields.Deadline,
            PriceChange = fields.PriceInfo.PriceChange,
            TotalPaid = ApiRounding.Round2(fields.PriceInfo.TotalPaid),
            InTrial = fields.InTrial,
            UpcomingEvents = fields.Events.Select(ApiRounding.Round).ToList(),
        };
    }

    private static RecurringExpenseDetailResponse ToDetailResponse(
        RecurringExpense expense,
        DateOnly today,
        IReadOnlyList<ChargeRecord> allCharges,
        IReadOnlyList<PriceHistory> priceHistory,
        IReadOnlyList<ChargeRecordResponse> charges,
        IReadOnlyList<PriceHistoryResponse> priceHistoryResponses)
    {
        var fields = Calculate(expense, today, allCharges, priceHistory);

        return new RecurringExpenseDetailResponse
        {
            Id = expense.Id,
            Name = expense.Name,
            Description = expense.Description,
            Kind = expense.Kind,
            Status = expense.Status,
            IntervalCount = expense.IntervalCount,
            IntervalUnit = expense.IntervalUnit,
            AnchorDate = expense.AnchorDate,
            ActiveMonths = expense.ActiveMonths,
            StartDate = expense.StartDate,
            EndDate = expense.EndDate,
            AmountMode = expense.AmountMode,
            Amount = expense.Amount,
            AmountMin = expense.AmountMin,
            AmountMax = expense.AmountMax,
            CommitmentEndDate = expense.CommitmentEndDate,
            EarlyCancellationFee = expense.EarlyCancellationFee,
            PromoEndDate = expense.PromoEndDate,
            PriceAfterPromo = expense.PriceAfterPromo,
            TrialEndDate = expense.TrialEndDate,
            NoticeAmount = expense.NoticeAmount,
            NoticeUnit = expense.NoticeUnit,
            RemindBeforeCharge = expense.RemindBeforeCharge,
            RemindBeforeDeadline = expense.RemindBeforeDeadline,
            AccentColor = expense.AccentColor,
            Icon = expense.Icon,
            CatalogId = expense.CatalogId,
            IsDemo = expense.IsDemo,
            CreatedAt = expense.CreatedAt,
            UpdatedAt = expense.UpdatedAt,
            IsIncomplete = expense.IsIncomplete,
            MissingFields = expense.MissingFields,
            NextChargeDate = fields.Cycle?.NextChargeDate,
            PreviousChargeDate = fields.Cycle?.PreviousChargeDate,
            DaysUntilNextCharge = fields.Cycle?.DaysUntilNextCharge,
            CycleDays = fields.Cycle?.CycleDays,
            CycleProgress = fields.Cycle is null ? null : ApiRounding.Round2(fields.Cycle.CycleProgress),
            NextChargeAmount = ApiRounding.Round2(fields.Cost.CurrentChargeAmount),
            IsEstimate = fields.Cost.IsEstimate,
            ChargesPerYear = ApiRounding.Round2(fields.Cost.ChargesPerYear),
            AnnualCost = ApiRounding.Round2(fields.Cost.AnnualCost),
            MonthlyEquivalent = ApiRounding.Round2(fields.Cost.MonthlyEquivalent),
            CancellationDeadline = fields.Deadline,
            PriceChange = fields.PriceInfo.PriceChange,
            TotalPaid = ApiRounding.Round2(fields.PriceInfo.TotalPaid),
            InTrial = fields.InTrial,
            UpcomingEvents = fields.Events.Select(ApiRounding.Round).ToList(),
            Charges = charges,
            PriceHistory = priceHistoryResponses,
            PriceHistorySeries = fields.PriceInfo.PriceHistorySeries,
        };
    }
}

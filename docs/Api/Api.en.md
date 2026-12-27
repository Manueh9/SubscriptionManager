# 🌐 API Reference

🇬🇧 **English** | [🇪🇸 Español](./Api.es.md)

> HTTP endpoints exposed by the backend (ASP.NET Core Web API), what each one expects and returns, including status codes. See [Database](../Database/Database.en.md) for the underlying schema.
>
> **Status (Phases 2 through 7 complete, Phase 8 — frontend — in progress)**: every endpoint from spec section 7 is implemented, including spec 7.1's calculated fields (`nextChargeDate`, `cycleProgress`, `cancellationDeadline`, `priceChange`, `totalPaid`, `upcomingEvents`...), `POST /api/expenses/preview` (with `catalogId` filling in defaults, spec 10.4), `GET`/`PUT /api/settings`, `GET /api/summary`, `GET /api/forecast`, and `GET /api/catalog`/`GET /api/catalog/{id}`. From spec 7.4 (statement import), already implemented: `POST /api/imports`, `POST /api/imports/{id}/files`, `PUT .../mapping`, `GET .../detections`, `DELETE /api/imports/{id}` and `POST .../commit` (creates or merges with an existing expense, reports `priceChangeCandidates`, and accepts checked annual suggestions) — Phase 4 entirely. From spec 11.3 (ICS calendar), `GET /api/calendar.ics` and `GET /api/expenses/{id}/calendar.ics` — Phase 5 entirely. From spec 11.1 (backup), `GET /api/backup` and `POST /api/backup/restore`; from spec 11.2 (Wallos), `POST /api/import/wallos/preview` and `POST /api/import/wallos/commit` — Phase 6 entirely (pending verification of the mapping against a real Wallos export — see the CodeGuide). From spec 11.4 (demo mode), `POST /api/demo` and `DELETE /api/demo`, with `IsDemo` propagated to whatever the user creates while the demo lasts — Phase 7 entirely. Phase 8 (frontend) has started: so far just CORS in `Program.cs` for Vite's dev server (see the note below) — no new endpoint yet.

---

## 📋 Table of Contents

1. [General Notes](#general-notes)
2. [Expenses](#-expenses)
3. [Settings](#-settings)
4. [Summary](#-summary)
5. [Forecast](#-forecast)
6. [Catalog](#-catalog)
7. [Imports](#-imports)
8. [Calendar](#-calendar)
9. [Backup](#-backup)
10. [Wallos](#-wallos)
11. [Demo](#-demo)
12. [Status Code Reference](#-status-code-reference)

---

## ℹ️ General Notes <a id="general-notes"></a>

- Base URL (local dev): `http://localhost:<port>/api` (the port comes from `Properties/launchSettings.json`).
- All requests/responses use `Content-Type: application/json`.
- There's currently **no authentication** — the app is local-first and single-user (see [Project Scope](../ProjectScope/ProjectScope.en.md)).
- CORS (Phase 8, mini-phase A): enabled only in `Development`, restricted to Vite's dev server origin (`http://localhost:5173`) — any other origin gets no `Access-Control-Allow-Origin` header back. No policy exists in production yet, since nothing serves the built frontend from a different origin.
- ✅ Two global exception handlers (registered via `app.UseExceptionHandler()`) turn expected failures into the right status code instead of an uncontrolled `500`: `ArgumentExceptionHandler` translates domain-validation failures (`ArgumentException`/`ArgumentOutOfRangeException` — an empty `name`, an `amount` that doesn't fit `amountMode`, changing the status to the same value...) into `400 Bad Request`. `DbUpdateExceptionHandler` (real database-constraint violations → `409 Conflict`) is still registered, but `RecurringExpensesController` has no write today that could hit a unique constraint — unlike the old model, `RecurringExpense.Name` has no uniqueness constraint at all (decided with Manuel, spec 4.3). `POST /api/demo` (Phase 7) does return `409` in practice, but on its own, with `Problem(statusCode: 409, ...)` — not through either of these two handlers.
- ✅ `kind`, `intervalUnit`, `amountMode`, `noticeUnit` and `status` are validated against their enum's defined values (via `[EnumDataType]`). An undefined value (e.g. `"kind": 999`) is rejected with `400 Bad Request` by ASP.NET Core's built-in `[ApiController]` model validation — it never reaches the domain layer or gets saved. This response has a somewhat different shape from an `ArgumentException`'s: `{"title": "Petición no válida.", "status": 400, "errors": {"kind": ["El tipo de gasto indicado no es válido."]}}` (a `ValidationProblemDetails`, not the plain `ProblemDetails` the exception handlers return). The title, message and the `errors` dictionary's keys (camelCase) are customized in `Program.cs`, via `SpanishProblemDetails.Customize`.
- `GET /api/expenses`'s `status` filter is different: it's a plain `string` (accepts `"all"`, which isn't an enum value), validated by hand in the controller, not with `[EnumDataType]`.
- ✅ Enums serialize as their C# member name (`"status": "Active"`, not `"status": 0`) — a `JsonStringEnumConverter` registered in `Program.cs` via `AddJsonOptions`. On deserialization, an undefined numeric value (`"kind": 999`) is still accepted at this step (`AllowIntegerValues` defaults to true) and rejected afterward by `[EnumDataType]`, same as before this converter existed.
- ✅ Every expense the API returns (on any of these endpoints, preview included) carries spec 7.1's calculated fields, computed by Phase 2's `Calculation/` engine against "today" (`TimeProvider`, injected into the controller). See [Calculation.es.md](../CodeGuide/Calculation.es.md) (Spanish only) for how each one is calculated.

```mermaid
flowchart TD
    Start(["Request arrives"]) --> MV{"Model validation<br/>(e.g. [EnumDataType] on<br/>kind / status)"}
    MV -- invalid --> MV400["400 Bad Request<br/>(ValidationProblemDetails)<br/>the action never runs"]
    MV -- valid --> Action["Controller action runs"]
    Action -- "upfront checks fail<br/>(e.g. id not found)" --> Explicit["404 Not Found / 400 Bad Request<br/>returned by the action,<br/>with a specific message"]
    Action -- "goes to SaveChangesAsync" --> Save{"Save result?"}
    Save -- "succeeds" --> Ok["200 / 201 / 204"]
    Action -- "throws (domain rule)" --> EH
    EH{"Unhandled exception type?"}
    EH -- "ArgumentException /<br/>ArgumentOutOfRangeException" --> AEH["ArgumentExceptionHandler<br/>400 Bad Request"]
    EH -- "anything else" --> Unhandled["500 Internal Server Error"]
```

---

## 📁 Expenses

Recurring expenses (`RecurringExpense`) and their manual charges (`ChargeRecord`), nested under the expense they belong to. Price history (`PriceHistory`) isn't its own resource — it's embedded in each expense's detail.

### `GET /api/expenses?status=active|paused|cancelled|all`

Lists expenses. `status` defaults to `active`; `all` lists every status. Ordered by `nextChargeDate` ascending (spec 7.1) — expenses without one (`Paused`/`Cancelled`/incomplete) go last.

**`200 OK` Response**
```json
[
  {
    "id": 11,
    "name": "Seguro de hogar",
    "description": "",
    "kind": "Insurance",
    "status": "Active",
    "intervalCount": 1,
    "intervalUnit": "Year",
    "anchorDate": "2027-01-15",
    "activeMonths": null,
    "startDate": "2026-01-15",
    "endDate": null,
    "amountMode": "Fixed",
    "amount": 286.00,
    "amountMin": null,
    "amountMax": null,
    "commitmentEndDate": null,
    "earlyCancellationFee": null,
    "promoEndDate": null,
    "priceAfterPromo": null,
    "trialEndDate": null,
    "noticeAmount": 1,
    "noticeUnit": "Month",
    "remindBeforeCharge": true,
    "remindBeforeDeadline": true,
    "accentColor": "#50BEAA",
    "icon": "home",
    "catalogId": null,
    "isDemo": false,
    "createdAt": "2026-01-15T10:00:00Z",
    "updatedAt": "2026-01-15T10:00:00Z",
    "isIncomplete": false,
    "missingFields": [],
    "nextChargeDate": "2027-01-15",
    "previousChargeDate": "2026-01-15",
    "daysUntilNextCharge": 56,
    "cycleDays": 365,
    "cycleProgress": 0.85,
    "nextChargeAmount": 286.00,
    "isEstimate": false,
    "chargesPerYear": 1,
    "annualCost": 286.00,
    "monthlyEquivalent": 23.83,
    "cancellationDeadline": { "date": "2026-12-15", "daysLeft": 25, "renewalDate": "2027-01-15" },
    "priceChange": { "from": 262.40, "to": 286.00, "percent": 8.99, "fromDate": "2025-01-15", "toDate": "2026-01-15" },
    "totalPaid": 1039.20,
    "inTrial": false,
    "upcomingEvents": [ { "expenseId": 11, "expenseName": "Seguro de hogar", "kind": "Insurance", "accentColor": "#50BEAA", "type": "CancellationDeadline", "date": "2026-12-15", "daysLeft": 25, "renewalDate": "2027-01-15", "noticeAmount": 1, "noticeUnit": "Month" } ]
  }
]
```
The five "ring" fields (`nextChargeDate`..`cycleProgress`) go `null` together when the expense has no planned charges (`Paused`/`Cancelled`/incomplete — spec 5.1); every other calculated field is never `null` (`chargesPerYear`/`annualCost`/`monthlyEquivalent`/`nextChargeAmount` are `0` in that case, `cancellationDeadline`/`priceChange` are individually `null` when they don't apply, and `upcomingEvents` is `[]`).

**`400 Bad Request` Response** — `status` isn't `active`/`paused`/`cancelled`/`all`.

---

### `GET /api/expenses/{id}`

An expense's detail: the same fields as above, plus `charges` (the last 24, most recent first), `priceHistory` (complete) and `priceHistorySeries` (spec 5.6 — the chart's points: the actual `charges` if there are any, otherwise `priceHistory`'s own points).

**`200 OK` Response**
```json
{
  "id": 11,
  "name": "Seguro de hogar",
  "...": "... same fields as the list ...",
  "charges": [
    { "id": 3, "recurringExpenseId": 11, "date": "2026-11-26", "amount": 61.40, "source": "Manual", "bankConcept": null, "isDemo": false, "createdAt": "2026-11-26T10:00:00Z" }
  ],
  "priceHistory": [
    { "id": 1, "recurringExpenseId": 11, "oldPrice": 262.40, "newPrice": 286.00, "changedAt": "2026-01-15T10:00:00Z" }
  ],
  "priceHistorySeries": [
    { "date": "2026-11-26", "amount": 61.40 }
  ]
}
```

**`404 Not Found` Response** — no expense exists with that `id` (empty body).

---

### `POST /api/expenses/preview`

Takes the same body as `POST /api/expenses` and returns the calculated fields **without saving anything** — feeds the form's "this is how it'll look" preview (spec 7.1). The response's expense has `id: 0` (it was never persisted) and empty `charges`/`priceHistory` for calculation purposes (`totalPaid: 0`, no `priceChange`), because it doesn't really exist yet.

**Body** — same as `POST /api/expenses`.

**`200 OK` Response** — same shape as one item of `GET /api/expenses` (minus `charges`/`priceHistory`/`priceHistorySeries`, which are detail-only).

**`400 Bad Request` Response** — the same rules as `POST /api/expenses`.

---

### `POST /api/expenses`

Creates an expense. `name`/`kind`/`intervalCount`/`intervalUnit`/`amountMode` default per spec 4.3 if omitted (`name` can only end up genuinely empty if there's no `catalogId` to fill it in either — see below). If `anchorDate` is missing, or the amount field `amountMode` needs, it's still created, just with `isIncomplete: true`.

**Minimal body**
```json
{ "name": "Netflix", "kind": "Subscription", "amount": 15.99 }
```

**`catalogId`** (spec 10.4): if it's given and matches a real catalog item (`GET /api/catalog/{id}`), whichever of these fields the request doesn't include gets that item's default instead: `name`, `kind`, `intervalCount`, `intervalUnit`, `amountMode`, `activeMonths`, `noticeAmount`/`noticeUnit`, `accentColor`, `icon`. A field that *is* in the request is never overridden, even if it happens to match what the catalog would have set. An unrecognized `catalogId` is silently ignored (doesn't reject the request) — the value is still stored in `catalogId` either way.

```json
{ "catalogId": "seguro-hogar", "amount": 286.00, "anchorDate": "2026-01-15" }
```
With that body, the created expense comes back with `name: "Seguro de hogar"`, `kind: "Insurance"`, `intervalCount: 1`, `intervalUnit: "Year"`, `noticeAmount: 1`, `noticeUnit: "Month"`, `accentColor: "#50BEAA"` and `icon: "home"` — none of which were in the request body.

**`201 Created` Response** — the created expense, same shape as `GET /api/expenses/{id}` minus `charges`/`priceHistory`. `Location` header pointing to `GET /api/expenses/{id}`.

**`400 Bad Request` Response** — any spec 4.3 rule (empty name — neither in the request nor from the catalog —, `amountMax < amountMin`, `activeMonths` with a yearly unit, a notice period missing its pair, an invalid color/icon...), or an undefined enum value.

---

### `PUT /api/expenses/{id}`

Updates an expense. If `amountMode` is `Fixed` and `amount` changes from the stored value, records a `PriceHistory` entry — unless the expense had no amount yet (it was incomplete): completing it for the first time doesn't generate history. `amountMode`, `amountMin` and `amountMax` can't be changed this way yet.

**`200 OK` Response** — the updated expense.

**`400 Bad Request` Response** — a domain rule, or trying to leave a `Fixed` expense with no amount (`null`).

**`404 Not Found` Response** — no expense exists with that `id`.

---

### `POST /api/expenses/{id}/status`

Changes an expense's status.

**Body**
```json
{ "status": "Paused" }
```

**`200 OK` Response** — the updated expense.

**`400 Bad Request` Response** — the new status equals the current one, or isn't a defined value.

**`404 Not Found` Response** — no expense exists with that `id`.

---

### `DELETE /api/expenses/{id}`

Deletes an expense, along with its `charges` and `priceHistory` (both cascade).

**`204 No Content` Response.**

**`404 Not Found` Response** — no expense exists with that `id`.

---

### `POST /api/expenses/{id}/charges`

Registers a manual charge (`source` is always `"Manual"` — imported ones will be created by Phase 4's importer, not this endpoint).

**Body**
```json
{ "date": "2026-11-26", "amount": 61.40 }
```

**`201 Created` Response** — the created charge.

**`400 Bad Request` Response** — `amount` isn't greater than zero.

**`404 Not Found` Response** — no expense exists with that `id`.

---

### `DELETE /api/expenses/{id}/charges/{chargeId}`

Deletes a charge — only if it belongs to the `{id}` expense in the route.

**`204 No Content` Response.**

**`404 Not Found` Response** — no expense exists with that `id`, or no charge with that `chargeId` **belonging to that expense**.

---

### `GET /api/expenses/{id}/calendar.ics`

Spec 11.3/7.4: just this expense's own events — cancellation deadline, promo/trial/commitment end, and its charges for the next 12 months. Feeds the "Add the deadline to my calendar" button.

**`200 OK` Response** — a downloadable `.ics` file:
- `Content-Type: text/calendar; charset=utf-8`
- `Content-Disposition: attachment; filename="subscription-manager.ics"`

**`404 Not Found` Response** — no expense exists with that `id`.

---

## ⚙️ Settings

The app's settings (`AppSettings`, spec 4.7) — a single row, with no `id` in the response since more than one would never make sense.

### `GET /api/settings`

**`200 OK` Response**
```json
{
  "paydayDay": 25,
  "paymentsPerYear": 14,
  "extraPayMonths": 2080,
  "reminderDaysBefore": 3,
  "reminderHour": 20,
  "isDemo": false
}
```
If the row doesn't exist yet (e.g. a database created without going through Phase 1's migration, like the tests'), this endpoint creates it with spec 4.7's defaults instead of returning `404` — there's nowhere else it could be created, so there'd be no point making a client know that ahead of time.

---

### `PUT /api/settings`

Updates the settings. Doesn't include `isDemo` — turning demo mode on/off is Phase 7's concern, not this endpoint's.

**Body**
```json
{ "paydayDay": 25, "paymentsPerYear": 14, "extraPayMonths": 2080, "reminderDaysBefore": 3, "reminderHour": 20 }
```

**`200 OK` Response** — the updated settings.

**`400 Bad Request` Response** — any spec 4.7 rule (`paymentsPerYear` other than 12/14, 14 payments without exactly 2 extra-pay months marked, `paydayDay`/`reminderDaysBefore`/`reminderHour` out of range).

---

## 📊 Summary

### `GET /api/summary`

The dashboard summary (spec 5.7), across every expense at once.

**`200 OK` Response**
```json
{
  "annualTotal": 1234.56,
  "monthlyTotal": 102.88,
  "activeCount": 8,
  "incompleteCount": 1,
  "trialCount": 0,
  "inactiveCount": 2,
  "next30Days": { "total": 45.97, "count": 3, "until": "2026-07-15" },
  "monthlyToSetAside": 38.50,
  "byKind": [
    {
      "kind": "Insurance",
      "annual": 500.00,
      "monthly": 41.67,
      "expenses": [ { "id": 11, "name": "Seguro de hogar", "annual": 500.00, "monthly": 41.67, "accentColor": "#50BEAA" } ]
    }
  ],
  "upcomingEvents": [ { "expenseId": 11, "expenseName": "Seguro de hogar", "kind": "Insurance", "accentColor": "#50BEAA", "type": "CancellationDeadline", "date": "2026-12-15", "daysLeft": 25, "renewalDate": "2027-01-15", "noticeAmount": 1, "noticeUnit": "Month" } ]
}
```
`annualTotal`/`monthlyTotal`/`activeCount`/`monthlyToSetAside`/`byKind` only count expenses that are active, complete, and not in trial (the sentence that opens spec 5.7). `incompleteCount`/`trialCount`/`inactiveCount` (paused + cancelled) are the other three categories, mutually exclusive with that one and with each other — each expense counts in exactly one of the four. `next30Days` is the spec's own explicit exception: if an expense is still in trial today but its trial ends within the 30-day window, the real charge that lands right after the trial still counts here, even though that same expense doesn't add to `annualTotal` or `activeCount`. `upcomingEvents` is spec 5.5's combined list — every expense's events (without the restriction above: it includes `PromoEnd`/`TrialEnd`/`CommitmentEnd` from any expense, counted or not), re-sorted by date and then by name.

No parameters — the summary is always over every expense, there's nothing to filter.

---

## 📅 Forecast

### `GET /api/forecast?days=90`

The charge forecast, payday and savings bucket (spec 5.8, 5.9). `days` between 1 and 365, defaulting to 90 — the window is `[today, today + days]`, inclusive.

**`200 OK` Response**
```json
{
  "charges": [
    { "date": "2026-06-20", "expenseId": 3, "name": "Netflix", "kind": "Subscription", "amount": 15.99, "isEstimate": false, "accentColor": "#8C9BB4" }
  ],
  "months": [
    { "year": 2026, "month": 6, "from": "2026-06-15", "to": "2026-06-30", "isPartial": true, "total": 45.97, "count": 3, "isMostExpensive": false },
    { "year": 2026, "month": 7, "from": "2026-07-01", "to": "2026-09-13", "isPartial": true, "total": 310.20, "count": 9, "isMostExpensive": true }
  ],
  "paydays": [ { "date": "2026-06-25", "isExtraPay": false } ],
  "beforeNextPayday": { "until": "2026-06-25", "total": 15.99, "count": 1 },
  "betweenPaydays": { "from": "2026-06-25", "to": "2026-07-25", "total": 64.80, "count": 2, "includesExtraPay": false },
  "hucha": {
    "monthlyAmount": 38.50,
    "items": [ { "expenseId": 11, "name": "Seguro de hogar", "nextDate": "2027-01-15", "nextAmount": 286.00, "monthlyShare": 23.83, "shouldHaveSaved": 110.25 } ]
  }
}
```
`months` has one block per calendar month touching the window (even with no charges), with `from`/`to` clipped to the window's edges when the month is cut off (`isPartial: true`). `isMostExpensive` marks exactly one month, the highest `total` — the first one, on a tie.

`paydays`/`beforeNextPayday`/`betweenPaydays` go `null` all together when `GET /api/settings` has `paydayDay: null` — with no payroll configured, there's nothing to compute here. When they do exist, `beforeNextPayday`/`betweenPaydays` aren't bounded by `days`: the next payday (and the one after it) are a real calendar fact, so they're computed even if they fall beyond the requested window.

`hucha` is always present — over expenses that are active, complete, not currently in trial, and with `chargesPerYear ≤ 6` (same population as `monthlyToSetAside` in the summary, spec 5.7). An expense with no upcoming charge (e.g. its `endDate` already passed) doesn't show up in `items`.

**`400 Bad Request` Response** — `days` isn't between 1 and 365.

---

## 📚 Catalog

The embedded catalog of ~33 known Spanish services (spec section 10) — read-only data, none of these endpoints write anything.

### `GET /api/catalog?q=iber`

Searches by name and alias, ignoring case and accents. Max 10 results. No `q` returns everything (all 33).

**`200 OK` Response**
```json
[
  {
    "id": "netflix",
    "name": "Netflix",
    "aliases": [],
    "kind": "Subscription",
    "intervalCount": 1,
    "intervalUnit": "Month",
    "amountMode": "Fixed",
    "activeMonths": null,
    "notice": null,
    "suggestIfMissing": false,
    "accentColor": "#E12D37",
    "icon": "play",
    "bankPatterns": ["NETFLIX"],
    "verified": true
  }
]
```

---

### `GET /api/catalog/{id}`

**`200 OK` Response** — the item, same shape as one from the list above.

**`404 Not Found` Response** — no item exists with that `id`.

---

## 📥 Imports

The bank statement importer (spec 9). Sessions live only in memory (`IMemoryCache`, 30-minute sliding expiration, spec 9.9) — never in the database, and the file itself is never written to disk. `POST .../commit` (mini-phase H, complete) creates or merges the detections' expenses, accepts checked annual suggestions, and closes the session — Phase 4 is now entirely complete.

### `POST /api/imports`

`multipart/form-data`, field `file`. Creates a new session with that one file already analyzed.

**`200 OK` Response**
```json
{
  "importId": "8f0c2a1e9b3d4c7f8a6e5d4c3b2a1908",
  "files": [
    {
      "fileId": "a1b2c3d4e5f647a8b9c0d1e2f3a4b5c6",
      "fileName": "movimientos.csv",
      "sheetName": "",
      "sheets": [""],
      "rowCount": 3,
      "dateFrom": "2026-02-01",
      "dateTo": "2026-02-05",
      "mapping": { "dateColumn": 0, "conceptColumn": 1, "amountColumn": 2, "debitColumn": null, "creditColumn": null, "signColumn": null },
      "columns": ["Fecha", "Concepto", "Importe"],
      "mappingConfidence": "High",
      "needsConfirmation": false,
      "usedSavedProfile": false,
      "sampleRows": [{ "date": "2026-02-01", "concept": "SUPERMERCADO", "amount": -45.20 }],
      "skippedRows": 0
    }
  ]
}
```
A CSV always has `sheetName: ""` and `sheets: [""]` — a CSV has no real sheets (spec 9.2); an `.xlsx`/`.xls` carries the real names here.

**`400 Bad Request` Response** — a file over 10MB or with more than 50,000 rows (spec 9.2), with a Spanish error message.

---

### `POST /api/imports/{id}/files`

`multipart/form-data`, field `file`. Adds another file to the same session (another bank, or another period). Same response shape as above, with the new file appended to `files`.

**`404 Not Found` Response** — the session doesn't exist or has expired:
```json
{ "title": "No encontrado.", "status": 404, "detail": "La importación ha caducado. Vuelve a subir el fichero." }
```

---

### `PUT /api/imports/{id}/files/{fileId}/mapping`

Corrects the column mapping, the sheet, or both at once. Re-analyzes that one file and returns only its own result (not the whole session).

**Request body** — both fields are optional, but at least one is needed to actually correct something:
```json
{
  "sheetName": "Movimientos",
  "mapping": { "dateColumn": 0, "conceptColumn": 2, "amountColumn": 3, "debitColumn": null, "creditColumn": null, "signColumn": null }
}
```
If `mapping` is omitted, detection runs again by content (or a saved profile) on the given sheet. If `sheetName` is omitted, the file keeps whichever sheet it already had — it never picks a new one automatically on its own. A manually corrected mapping always comes back with `mappingConfidence: "High"` and `needsConfirmation: false`: the user themself just confirmed it.

**`200 OK` Response** — the file, same shape as one of `files` in `POST /api/imports`.

**`404 Not Found` Response** — the session doesn't exist or has expired (same message as above), or the session exists but `fileId` doesn't belong to it (no special message, same as `DELETE /api/expenses/{id}/charges/{chargeId}` with a `chargeId` that doesn't exist).

---

### `GET /api/imports/{id}/detections`

Runs spec 9.6 (recurring-charge detection) and 9.7 (suggested annual items) over every file's movements in the session together, fresh on every call — no detection state is kept between requests.

**`200 OK` Response**
```json
{
  "detections": [
    {
      "detectionId": "f1e2d3c4b5a647f8a9b0c1d2e3f4a5b6",
      "name": "Netflix",
      "kind": "Subscription",
      "accentColor": "#E12D37",
      "icon": "play",
      "intervalCount": 1,
      "intervalUnit": "Month",
      "amountMode": "Fixed",
      "amount": 12.99,
      "anchorDate": "2026-02-05",
      "activeMonthsSuggestion": null,
      "confidence": "High",
      "bankConcept": "NETFLIX.COM",
      "movements": [{ "date": "2026-02-05", "concept": "NETFLIX.COM", "amount": -12.99 }],
      "catalogId": "netflix"
    }
  ],
  "discarded": [
    { "detectionId": "...", "name": "Bar La Esquina", "confidence": "NotLikelyFixed", "catalogId": null, "...": "..." }
  ],
  "annualSuggestions": {
    "coveredMonths": 6,
    "items": [{ "id": "ibi", "name": "IBI", "...": "..." }]
  }
}
```
`detections` are the charges with `High` or `Medium` confidence — the ones actually proposed as fixed expenses. `discarded` is spec 9.6's "probablemente no son gastos fijos" bucket (`NotLikelyFixed` confidence), at most 10, ordered by charge count. `annualSuggestions.items` reuses `GET /api/catalog`'s own shape as-is — full catalog items, not detections.

**`404 Not Found` Response** — the session doesn't exist or has expired (same message as the other import endpoints).

---

### `POST /api/imports/{id}/commit`

Confirms the accepted detections and the checked annual suggestions, inside a transaction. For each detection: if a `RecurringExpense` already exists with the same `catalogId` or the same name and kind, adds only the `ChargeRecord`s it doesn't already have (duplicates are skipped by `DedupKey`); otherwise creates a new expense with its charges. If the existing expense is `Fixed` and its current `Amount` doesn't match the newly imported amount, it's reported in `priceChangeCandidates` **without changing it** — the UI decides whether to ask the user, and if they agree, issues the normal `PUT /api/expenses/{id}`. For each accepted annual `catalogId` (mini-phase H3): creates an **incomplete** expense (no `amount`, no `anchorDate`) with the catalog's own defaults, exactly like a manual addition via `POST /api/expenses` — a `catalogId` that no longer exists in the catalog is ignored. Deletes the session when done.

**Request body** — the detections the UI already had from `GET .../detections`, with the user's edits already applied (name, kind, amount, interval, active months), plus whichever `catalogId`s from `annualSuggestions.items` the user checked. No `detectionId` at all: detections aren't kept between requests, so there's nothing to look one up against.
```json
{
  "detections": [
    {
      "name": "Netflix", "kind": "Subscription", "accentColor": "#E12D37", "icon": "play",
      "intervalCount": 1, "intervalUnit": "Month", "amountMode": "Fixed", "amount": 12.99,
      "anchorDate": "2026-02-05", "activeMonths": null, "catalogId": "netflix",
      "movements": [{ "date": "2026-02-05", "concept": "NETFLIX.COM", "amount": -12.99 }]
    }
  ],
  "acceptedAnnualCatalogIds": ["ibi"]
}
```

**`200 OK` Response** — one brand-new detection expense plus one incomplete annual expense (`createdExpenseIds`), and, separately, a later statement that merges into the existing Netflix and detects a price increase:
```json
{ "createdExpenseIds": [42, 43], "updatedExpenseIds": [], "priceChangeCandidates": [] }
```
```json
{ "createdExpenseIds": [], "updatedExpenseIds": [42], "priceChangeCandidates": [{ "expenseId": 42, "currentAmount": 12.99, "newAmount": 13.99 }] }
```

**`404 Not Found` Response** — the session doesn't exist or has expired (same message as the other import endpoints).

---

### `DELETE /api/imports/{id}`

Cancels and deletes the session — no file and no detection survives. No need to have reached `GET .../detections` first; it can be cancelled at any point.

**`204 No Content` Response** — no body.

**`404 Not Found` Response** — the session doesn't exist or has already expired (same message as the other import endpoints).

---

## 📅 Calendar

The `.ics` calendar (spec 11.3). A homegrown generator, no external libraries — see [Calendar.es.md](../CodeGuide/Calendar.es.md).

### `GET /api/calendar.ics`

The full calendar for the next 12 months: one event per future charge of every expense, its cancellation deadline, and the end of any promo/trial/commitment period.

**`200 OK` Response** — a downloadable `.ics` file:
- `Content-Type: text/calendar; charset=utf-8`
- `Content-Disposition: attachment; filename="subscription-manager.ics"`

The file doesn't auto-update — if an expense changes, it has to be regenerated.

---

## 💾 Backup

The app's own JSON backup format (spec 11.1) — see [Backup.es.md](../CodeGuide/Backup.es.md).

### `GET /api/backup`

Exports everything: settings, expenses with their charges and price history, and saved import profiles. Excludes any `IsDemo` data. No calculated field (Phase 2's `nextChargeDate`, `cycleProgress`...) travels in the backup — only the columns that are actually stored.

**`200 OK` Response** — a downloadable `.json` file:
- `Content-Type: application/json; charset=utf-8`
- `Content-Disposition: attachment; filename="subscription-manager-2026-11-20.json"` (the date is the export's own moment)

```json
{
  "format": "subscription-manager-backup",
  "version": 1,
  "exportedAt": "2026-11-20T18:00:00Z",
  "settings": { "paydayDay": 25, "paymentsPerYear": 12, "extraPayMonths": 2080, "reminderDaysBefore": 7, "reminderHour": 9, "isDemo": false },
  "expenses": [
    {
      "id": 42, "name": "Netflix", "kind": "Subscription", "amountMode": "Fixed", "amount": 14.99,
      "charges": [{ "id": 101, "date": "2026-11-15", "amount": 14.99, "source": "Manual" }],
      "priceHistory": []
    }
  ],
  "importProfiles": []
}
```

---

### `POST /api/backup/restore`

Spec 11.1: restores a backup (multipart, `file` field). Validates `format`/`version`, backs up the current `.db` to `backups/` first, and **replaces all current data** with the backup's, inside a transaction — if anything fails, nothing changes. Every row gets a fresh id on restore (the file's own ids aren't reused); price history keeps its exact date.

**The UI must ask for confirmation before calling this endpoint**: "This will replace all your current data".

**`204 No Content` Response.**

**`400 Bad Request` Response** — the file isn't valid JSON, isn't a recognized backup (`format` doesn't match), or its `version` isn't supported.

---

## 📲 Wallos

Importing subscriptions from a Wallos export (spec 11.2) — see [Wallos.es.md](../CodeGuide/Wallos.es.md). No session at all: `commit` receives the full list of chosen candidates, already edited if needed, not an id pointing at something saved from the previous step.

### `POST /api/import/wallos/preview`

Uploads the JSON Wallos exported (multipart, `file` field) and returns the whole list of mapped subscriptions, with their warnings — nothing is saved yet. Accepts both of Wallos's formats (human-readable or database-row keys, case-insensitive), as a bare array or one wrapped in `subscriptions`.

**`200 OK` Response**
```json
{
  "candidates": [
    {
      "name": "Netflix", "kind": "Subscription", "accentColor": "#E12D37", "icon": "play", "catalogId": "netflix",
      "intervalCount": 1, "intervalUnit": "Month", "amount": 12.99, "anchorDate": "2027-02-15",
      "status": "Active", "description": "Shared with family\nhttps://netflix.com",
      "warnings": []
    },
    {
      "name": "Mystery Charge", "kind": "Subscription", "accentColor": null, "icon": null, "catalogId": null,
      "intervalCount": 1, "intervalUnit": "Month", "amount": 9.99, "anchorDate": null,
      "status": "Active", "description": "",
      "warnings": ["Ciclo no reconocido: revísalo"]
    }
  ]
}
```

**`400 Bad Request` Response** — the file isn't valid JSON.

---

### `POST /api/import/wallos/commit`

Creates one expense per candidate the body carries (whichever the user chose to import, with any edits applied), inside a transaction. Always `AmountMode: Fixed` — Wallos only gives a single price. Creates no `ChargeRecord` (Wallos carries no charge history) and doesn't check for an already-existing matching expense (spec 11.2 doesn't ask for that).

**Request body** — the same shape as each item in `preview`'s `candidates`, minus `warnings`:
```json
{
  "candidates": [
    {
      "name": "Netflix", "kind": "Subscription", "accentColor": null, "icon": null, "catalogId": "netflix",
      "intervalCount": 1, "intervalUnit": "Month", "amount": 12.99, "anchorDate": "2027-02-15",
      "status": "Active", "description": ""
    }
  ]
}
```

**`200 OK` Response**
```json
{ "createdExpenseIds": [42] }
```

---

## 🎭 Demo

Demo mode (spec 11.4) — see [Demo.es.md](../CodeGuide/Demo.es.md).

### `POST /api/demo`

Loads spec 6's test dataset (14 expenses), with `IsDemo = true` and every date shifted so it always looks current. Sets `AppSettings.IsDemo = true`, payday the 28th, 14 payments.

**`204 No Content` Response.**

**`409 Conflict` Response** — at least one expense already exists (of any kind). Demo mode can only be turned on with an empty expense list.

---

### `DELETE /api/demo`

Deletes every expense (and its charges/history, cascading) marked `IsDemo`, and resets settings to their defaults.

**`204 No Content` Response.**

---

## 🔢 Status Code Reference

| Code | Meaning | When it's used |
|---|---|---|
| `200 OK` | Success, with a response body | Successful `GET`, `PUT` and `POST /status` (all return the updated expense, so the client doesn't need a separate `GET`); also `POST /api/expenses/preview` (never `201`, since it creates nothing). |
| `201 Created` | Resource created | `POST /api/expenses` and `POST /api/expenses/{id}/charges`. Includes a `Location` header. `POST /api/imports/{id}/commit` also creates expenses, but returns `200` (it can create several at once; there's no single `Location` that would make sense). |
| `204 No Content` | Success, no body | A successful `DELETE` (of the expense, a charge, or an import session). |
| `400 Bad Request` | Domain-validation failure, or an enum's | A spec 4.3 rule, an unrecognized filter `status`, changing the status to the same value, a non-positive charge `amount`, a spec 4.7 rule on `PUT /api/settings`, a `days` outside 1-365 on `GET /api/forecast`, or an undefined enum value. |
| `404 Not Found` | The resource doesn't exist | `GET`/`PUT`/`DELETE`/`POST /status`/`POST /charges`/`DELETE /charges/{chargeId}` with an `id` (or `chargeId`) that doesn't exist; `GET /api/catalog/{id}` with a catalog `id` that doesn't exist; or any `/api/imports` endpoint that needs a session (`POST .../files`, `PUT .../mapping`, `GET .../detections`, `POST .../commit`, `DELETE`) with one that doesn't exist or has expired (or, for `PUT .../mapping`, a `fileId` that doesn't belong to the session). |
| `409 Conflict` | The server's current state blocks the operation, not the request body | `POST /api/demo` when at least one expense already exists. |
| `500 Internal Server Error` | A genuinely unhandled exception | Not expected in normal use. |

---

<p align="center"><sub>Last updated: 2026-12-25 (Phase 8, mini-phase A)</sub></p>

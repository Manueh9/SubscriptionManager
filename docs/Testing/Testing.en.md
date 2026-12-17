# 🧪 Manual API Testing Guide

🇬🇧 **English** | [🇪🇸 Español](./Testing.es.md)

> How to manually exercise the endpoints described in the [API Reference](../Api/Api.en.md), either with the included `.http` file or with a tool like Bruno/Postman/Insomnia.

---

## 📋 Table of Contents

1. [Start the API](#-start-the-api)
2. [Option A — The `.http` File](#-option-a--the-http-file)
3. [Option B — Bruno / Postman / Insomnia](#-option-b--bruno--postman--insomnia)
4. [Option C — Automated Tests](#-option-c--automated-tests)
5. [Suggested Test Sequence](#-suggested-test-sequence)

---

## ▶️ Start the API

From `backend/src/SubscriptionManager.API`:

```
dotnet run
```

The console prints the URL it's listening on, e.g. `http://localhost:5166`. Keep this terminal open — the server stays running until you stop it (`Ctrl+C`). All requests below assume this base URL.

---

## 📄 Option A — The `.http` File

The project has `backend/src/SubscriptionManager.API/SubscriptionManager.API.http`, with ready-made requests for `RecurringExpenses` (`/api/expenses`): create, list, detail, update (including a price change that generates `PriceHistory`), change status, register and delete a manual charge, and the documented `400`/`404` cases.

1. Open it in **Rider** or **VS Code** (with the *REST Client* extension).
2. Click "Send Request" (or the ▶️ that appears above each block) on each `###`-separated request, top to bottom.
3. Requests that create something are named (`# @name createExpense`, `# @name registerCharge`), and requests below them reuse the returned `id` automatically (e.g. `{{createExpense.response.body.$.id}}`) — so running the file in order chains create → read → update → change status → register/delete a charge → delete without copying any id by hand.

There's no second file of exhaustive edge cases yet (like the old model's `UpcomingRenewals.http`) — there's no date calculation of its own to test until Phase 2.

---

## 📮 Option B — Bruno / Postman / Insomnia

There's no exported collection yet, so you build requests manually:

1. Create a new request.
2. Set the method (`GET`/`POST`/`PUT`/`DELETE`) and URL, e.g. `http://localhost:5166/api/expenses`.
3. For `POST`/`PUT`, add a header `Content-Type: application/json` and paste the JSON body (see examples in the [API Reference](../Api/Api.en.md)).
4. Send, and check the status code against what's documented there.

Example — create an expense:
```
POST http://localhost:5166/api/expenses
Content-Type: application/json

{ "name": "Netflix", "kind": "Subscription", "amount": 15.99 }
```

---

## 🤖 Option C — Automated Tests

`backend/tests/SubscriptionManager.API.Tests` is an xUnit project that exercises the same endpoints through `WebApplicationFactory`, against an isolated in-memory SQLite database (no manual server start needed). From `backend/tests/SubscriptionManager.API.Tests`:

```
dotnet test
```

`RecurringExpensesEndpointsTests` covers the happy path and the `400`/`404` edge cases of `/api/expenses` documented in the [API Reference](../Api/Api.en.md): creating (with and without `anchorDate`, flagging `isIncomplete`), listing with the `status` filter (including an unrecognized value → `400`), reading the detail, updating (without touching the amount, changing it on a `Fixed` expense → generates `PriceHistory`, completing an incomplete expense's amount → doesn't generate `PriceHistory`), changing status (including the no-op rejection), registering and deleting a manual charge, and deleting the whole expense. Since Phase 2 mini-phase E, it also covers spec 7.1's calculated fields: that an active, complete expense carries all of them (`nextChargeDate`, `chargesPerYear`, `annualCost`...), that an incomplete one carries them as `0` rather than `null` (except the "ring", which does go `null`), that a notice period produces a `cancellationDeadline` and its matching `upcomingEvents` entry, that `GET /api/expenses` orders by `nextChargeDate` with incomplete ones last, that `totalPaid`/`priceHistorySeries` reflect real charges, and that `POST /api/expenses/preview` returns the calculated fields without the expense ever showing up in a later listing. These tests use `WebApiFactory.Today` (see below) instead of dates relative to the real clock, so the calculations stay reproducible. Since Phase 3 mini-phase C, it also covers `catalogId` (spec 10.4): that `seguro-hogar` fills in name, kind, interval, notice, color and icon when the request doesn't send them; that a field the request *does* send (`kind`, `intervalUnit`) is never overridden by the catalog even when one exists; that an unrecognized `catalogId` doesn't reject the request; that still omitting both `catalogId` and `name` gives `400`; and that `POST /api/expenses/preview` applies the same defaults.

Some of the test files skip HTTP entirely, because what they cover is better tested as plain input/output on an isolated piece of logic than through a full round trip:

- `RecurringExpenseTests` covers the entity's constructor: the defaults (color/icon by `Kind`, `RemindBeforeCharge` computed from charges per year), when an expense counts as incomplete (`IsIncomplete`/`MissingFields`), every validation rule (`IntervalCount` range, `ActiveMonths` with a yearly unit, `AmountMax < AmountMin`, a notice period missing its pair, an invalid color/icon...), and its three behavior methods (`ChangeStatus`, `ChangeAmount` — with its `PriceHistory`, including completing an incomplete amount without generating one — and `UpdateDetails`, confirming the latter leaves the amount family and `Status` untouched).
- `ChargeCycleCalculatorTests` (Phase 2, mini-phase A) covers the charge-date calculation engine (spec 5.1): that a `Paused`/`Cancelled`/incomplete expense has no planned charges (`null`), the spec's own exact example of a monthly charge starting on the 31st (Feb 28, Mar 31, Apr 30, with no clipping carried over), a yearly charge starting on Feb 29 (clips to the 28th on non-leap years, returns to the 29th on the next leap one), multi-day/week intervals, the `ActiveMonths` filter with the spec's IBI example, and the `0.04` floor on `cycleProgress` right after a charge.
- `EstimatedChargeCalculatorTests` (Phase 2, mini-phase B) covers a charge's estimated amount (spec 5.2): `Fixed` uses `Amount`, `Approximate` the average of `AmountMin`/`AmountMax`, `Variable` the average of the 3 most recent charges (or fewer, or `Amount` if there are none), `PriceAfterPromo` before/after `PromoEndDate`, and that `isEstimate` depends only on the mode, even when the post-promo price applies.
- `ExpenseCostCalculatorTests` (Phase 2, mini-phase B) covers the annual/monthly cost (spec 5.3): the three exclusions that count as zero (not active, incomplete, in trial — with the strict `TrialEndDate > today` comparison), and the spec's two exact worked examples (extracurriculars September through June, IBI in two installments with active months).
- `RecurringExpenseOccurrencesTests` (Phase 2, mini-phase C; extended in mini-phase H) covers the full charges series (spec 5.1, the part mini-phase A didn't need): empty for a `Paused`/incomplete expense, that `FutureOccurrences` starts right at the requested date (inclusive), the `ActiveMonths` filter with the IBI example, skipping charges before `StartDate`, stopping outright once past `EndDate`, and that the charge landing exactly on `TrialEndDate` is still included. Since mini-phase H, it also covers `PreviousOccurrence` (spec 5.9): `null` when `Paused`, the last charge on or before today, that it's inclusive when today itself is a charge date, `null` when `StartDate` hasn't arrived yet, that it respects `EndDate` even walking backward (the case that actually justified extracting the shared filter), and the same `ActiveMonths` filter as `FutureOccurrences`.
- `CancellationDeadlineCalculatorTests` (Phase 2, mini-phase C) covers the cancellation deadline (spec 5.4): `null` with no notice period or a paused expense, and the spec's own two worked examples (yearly insurance with a 1-month notice: seen from Nov 20 it gives Dec 15's deadline for the January renewal; seen from Dec 20, with that deadline already passed, it rolls to next year's renewal), plus the day/week notice units.
- `UpcomingEventCalculatorTests` (Phase 2, mini-phase C) covers upcoming events (spec 5.5): an empty list when there's nothing to show, each of the four types individually (`CancellationDeadline`, `PromoEnd` with the before/after-promo amounts, `TrialEnd` with the first post-trial charge amount, `CommitmentEnd` with the fee), that an event beyond the 90-day window is excluded, and that several events for the same expense come back sorted by date.
- `ExpensePriceInfoCalculatorTests` (Phase 2, mini-phase D) covers the price change and total paid (spec 5.6): the spec's own home-insurance example (242.80€→286.00€, +8.99%, total paid 1,039.20€), that equal last-two-charge amounts don't produce a change (without falling back to `PriceHistory`), falling back to `PriceHistory` when there's no pair of charges at least 11 months apart, that a `PriceHistory` change older than 12 months is ignored, that there's nothing to show with neither charges nor history, that `totalPaid`/the chart series are always computed (not just for `Fixed` mode) even when `priceChange` isn't, and that the chart series comes from real charges when they exist and from `PriceHistory` otherwise.
- `ExpensesSummaryCalculatorTests` (Phase 2, mini-phase G) covers the dashboard summary (spec 5.7): that the annual/monthly totals only sum active, complete, not-currently-in-trial expenses; that each expense lands in exactly one of the four categories (active, incomplete, in trial, inactive); that an expense whose trial ends exactly today already counts as active, not "in trial" (the same strict comparison as spec 5.3); that `next30Days` includes charges within the 30-day window **inclusive** on both ends, and does count the first post-trial charge even while the expense is still in trial today; that the savings bucket (`monthlyToSetAside`) only sums expenses with `chargesPerYear ≤ 6`; that `byKind` groups and sorts descending at both levels (kinds, and expenses within each kind); and that `upcomingEvents` combines several expenses' events and re-sorts them by date and name. Every expense in these tests is deliberately `Fixed`-amount, so none needs real `ChargeRecord`s — a `RecurringExpense` built outside EF Core always has `Id == 0`, so several expenses with real charges in the same list would collide on that key.
- `ApiRoundingTests` covers `ApiRounding` (Phase 2, mini-phase G): that `Round2` rounds to 2 decimals with `MidpointRounding.AwayFromZero` (including a negative midpoint), and that `Round(UpcomingEvent)` rounds the event's own four amounts without touching the ones that are `null`. This incidentally covers a real gap that had slipped in during mini-phase E: `UpcomingEvent.CurrentChargeAmount`/`PriceAfterPromo`/`FirstChargeAfterTrialAmount`/`EarlyCancellationFee` were coming back unrounded, because the record was embedded wholesale into the response instead of being unpacked field by field.
- `ForecastCalculatorTests` (Phase 2, mini-phase H) covers the forecast, payday and savings bucket (spec 5.8, 5.9): that `charges` respects the `[today, today+days]` window inclusive on both ends and excludes `Paused` expenses; that `months` correctly clips partial months to the window's edges; that `isMostExpensive` marks the highest-total month and, on a tie, the chronologically first one; that payroll is `null` altogether with no `PaydayDay`; that the payday clips to the month's last day when `PaydayDay` exceeds it (e.g. 31 in February); that it correctly flags extra-pay months; that the "next payday" rolls to next month when today itself is a payday; that `beforeNextPayday`/`betweenPaydays` are computed even when they fall outside the requested `days` window; that the savings bucket only includes expenses with `chargesPerYear ≤ 6`; the exact worked example of the `shouldHaveSaved` formula (bimonthly, 100€ amount, exactly halfway between two charges: 100 × 31/61); that `shouldHaveSaved` is `0` with no previous charge; and that an expense with no upcoming charge doesn't show up in the bucket. Like `ExpensesSummaryCalculatorTests`, every expense is `Fixed`-amount so none needs real `ChargeRecord`s.
- `ForecastEndpointsTests` (Phase 2, mini-phase H) covers `GET /api/forecast` at the HTTP level: an empty forecast with no expenses, `400` with `days` outside 1-365, that a created expense shows up in `charges`, and that payroll gets computed once `PUT /api/settings` sets a `paydayDay`. For the same reason as `SummaryEndpointsTests`/`SettingsEndpointsTests`, it also doesn't share a `WebApiFactory` across tests.
- `CatalogServiceTests` (Phase 3, mini-phase A; extended in mini-phase B) loads the real embedded resource (not a test double) and checks: that it has all 33 items and the 2 `kindHints` from spec 10.2, that all 33 `id`s are unique, a handful of specific cases (`netflix`'s defaults, that `amazon-prime` comes back `verified: false` and `suggestIfMissing`, `seguro-hogar`'s notice period, `colegio`'s active-months mask, that `apple` is `AmountMode.Variable` because of its grouped charges, the insurance `kindHint`'s notice period), and — the test that actually matters — one parameterized (`[Theory]`/`TheoryData<string>`) test that builds a real `RecurringExpense` from each of the 33 items' own defaults, to catch right now if any catalog entry would ever violate a domain validation rule (an unrecognized icon, a malformed color...) — instead of discovering it later, as an unexplained `400` for someone who just picked an item from the catalog (mini-phase C). Since mini-phase B, it also covers `Search`/`FindById` (spec 7.3): that no `q` (or a blank one) returns all 33, that it searches by name ignoring case and accents (`circulacion` finds "Impuesto de circulación"), that it searches by alias and respects the 10-result cap — the latter two with a hand-built `CatalogDocument` (via `CatalogService`'s `internal` constructor), since the real catalog has no alias filled in anywhere — and that `FindById` is case-insensitive and returns `null` when nothing matches.
- `CatalogEndpointsTests` (Phase 3, mini-phase B) covers `GET /api/catalog`/`GET /api/catalog/{id}` at the HTTP level: that no `q` returns all 33, that `q=netflix` filters down to one, a single item's detail by `id`, and `404` with an `id` that doesn't exist.
- `SpreadsheetReaderTests` (Phase 4, mini-phase A) covers reading files into a grid (spec 9.2): format detection by content (the `PK` signature → `.xlsx`, the OLE signature → `.xls`, anything else → CSV), CSV delimiter detection (`;`, `,`, tab, `|`, including that it ignores ones inside a quoted field, and that it never picks a candidate that doesn't actually split anything), encoding detection (a recognized UTF-8 BOM, and falling back to Windows-1252 when the content isn't valid UTF-8), spec 9.2's two limits (`400` for size and for row count), and two end-to-end tests: a real CSV (with its encoding detected) and a real `.xlsx` generated with **ClosedXML** (a test-only dependency) with two sheets, checking that a date cell and a numeric one come back with their typed value (`Cell.Date`/`Cell.Number`), not just as text. There's no test reading a complete real `.xls` file — no already-installed library knows how to *write* that old format to produce a sample one; only its signature detection is covered directly.
- `DateParsingTests` (Phase 4, mini-phase B) covers date parsing (spec 9.5): all six listed text formats (including that `dd/MM/yy` is only valid with a slash, never a dash or a dot), that time gets ignored, `TryParseDate`'s full cascade (an already-typed cell → an Excel serial number, with `TryParseExcelSerialDate` checked via a real round trip through `DateTime.ToOADate`, not a made-up number → text), and `DetermineDayMonthOrder`'s three cases (first number > 12, second number > 12, neither → defaults to day-first), including that an ISO-shaped value doesn't count as evidence either way.
- `AmountParsingTests` (Phase 4, mini-phase B) covers amount parsing (spec 9.5) by literally reproducing the spec's own seven examples ("1.234,56", "-58,40", "58,40-", "1,234.56", "58.40 €", "EUR 58,40", "(58,40)"), that an already-numeric cell gets rounded to 2 decimals without going through text parsing at all, and `DetermineDecimalSeparator`'s three rules turned into a voting system — including the case where a value with a dot followed by exactly 3 digits doesn't count as evidence that the dot is the decimal one.
- `TextNormalizationTests` (Phase 4, mini-phase C) covers the shared normalization (spec 9.4): lowercase, accents stripped, trimmed, and internal whitespace collapsed to a single space.
- `ColumnSynonymsTests` (Phase 4, mini-phase C) covers spec 9.4's synonym lists — one case per field (date, concept, amount, debit, credit, balance, sign), that an unrelated word matches nothing, and the special "operation" hint (`MatchesOperationDateHint`), which recognizes "Fecha Operación"/"F. Operación" but not "Fecha Valor".
- `HeaderSignatureTests` (Phase 4, mini-phase C) covers the header signature: that the result is always 64 hex characters, that two headers differing only by case/accents/spacing produce the same signature, and that reordering the columns or adding one produces a different signature.
- `HeaderDetectionTests` (Phase 4, mini-phase C) covers finding the header row (spec 9.3): that it skips preamble rows (account holder, account number) and finds the real header; that when every row is a data row it reports "no header" (`HeaderRowIndex: null`); that a completely empty grid also reports "no header"; that only the first 30 rows are ever scanned; and that a row with header synonyms beats a plain-text row with no recognizable data row below it.
- `ColumnDetectionTests` (Phase 4, mini-phase C) covers column assignment (spec 9.4): the unambiguous case (date, concept, amount, `High` confidence); that it works the same way without a header, by content alone; the date tie-break by the "operation" synonym when both an operation-date and a value-date column exist; that the balance column is told apart from the amount column by the `balance[i] ≈ balance[i-1] + amount[i]` relation, also tested with the rows in reverse (newest first) order; debit and credit when there's no single amount column, including swapping them when the columns' order in the file doesn't match the header synonyms; the sign column (`D`/`H`) when the amount has no negatives; the concept tie-break by distinct-value count and average length when several text columns exist; `Low` confidence when no date column is found; ambiguity (and `Low`) when two equally valid columns could be the date and there's no header hint to break the tie; and that the mapping's decimal separator comes from the already-chosen amount column.
- `SavedImportProfilesTests` (Phase 4, mini-phase C) covers the pure bridge to `ImportProfile`: that `TryFind` finds the profile whose signature matches and returns `null` when none does, and that `ToColumnMapping` carries every field over from the profile with `High` confidence.
- `ChargeRecordTests` covers `ChargeRecord`'s constructor: that it takes the id from the `RecurringExpense` it's given, that `BankConcept`/`DedupKey` are stored when provided, and the three rejections (a non-positive `Amount`, an over-long `BankConcept`/`DedupKey`). Being immutable, there's no update method to test.
- `ImportProfileTests` covers `ImportProfile`: that `LastUsedAt` starts equal to `CreatedAt` and that `MarkUsed()` only moves the latter, that it accepts `AmountColumn` or the `DebitColumn`/`CreditColumn` pair but rejects every other combination (neither, only one of debit/credit, or both systems at once), that the header signature must be a valid SHA-256 hash, and that `DateFormat`/`DecimalSeparator` only accept the values the importer can actually recognize.
- `AppSettingsTests` covers `AppSettings`: the defaults (including the June-and-December extra-pay-months mask), that `UpdateSettings` changes the settings but never `IsDemo`, and the range rules (`PaydayDay`, `PaymentsPerYear` only 12 or 14, extra pay months with exactly 2 months when it's 14, `ReminderDaysBefore`, `ReminderHour`).
- `DbUpdateExceptionHandlerTests` calls the handler directly with a crafted `DbUpdateException`, confirming it claims a real `SQLITE_CONSTRAINT` violation (`409`) but leaves a transient error like a locked database unhandled (so it still surfaces as `500`).
- `TrySaveChangesTests` exercises the controllers' shared save helper against a real in-memory SQLite database (no HTTP), using `ImportProfile.HeaderSignature` (its one unique index today) to confirm SQLite genuinely reports a duplicate as a constraint violation — the assumption the helper rests on.
- `DatabaseMigrationServiceTests` freezes a real database (in a temp folder) on the first migration only, to confirm that starting up with a pending migration backs up the file before migrating and keeps only the 10 most recent backups — and that nothing happens when no migration is pending. Incidentally (not its original purpose), it's the only test that calls `Database.Migrate()` for real — which is why it's the one that caught, during Phase 1, that adding the new `Configuration` classes with no migration to match made EF Core refuse to start (`PendingModelChangesWarning`); the HTTP tests never noticed, since they use `EnsureCreated()` instead of migrations (see `WebApiFactory.cs`). Uses `FixedTimeProvider` (see below) for the backup timestamp.
- `ConvertToRecurringExpenseMigrationTests` tests Phase 1's real migration (`Migrations/20261216032503_ConvertToRecurringExpense.cs`) — the one that actually converts the data, not the one EF Core would have generated on its own (which would have dropped everything). It leaves a database on the last pre-Phase-1 migration, inserts rows with raw SQL (there's no `Category`/`Subscription` C# class left to construct them with), migrates to latest, and checks the result: the old `BillingCycle`/`Status` converted to the new enums, `AnchorDate`/`StartDate` trimmed to date-only, the category's name appended to `Description`, the color/icon/`RemindBeforeCharge` defaults, the `AppSettings` seed row, and that `PriceHistory` still links to the right expense. This test is what caught, in practice and not just on paper, the real `DROP TABLE "Categories"` problem explained in [Persistence.es.md](../CodeGuide/Persistence.es.md) — without real seeded data, it never would have surfaced.
- `StartupSecurityTests` calls `StartupSecurity.EnsureLoopbackOnly` directly with various URLs, confirming it accepts `localhost`/`127.0.0.1`/`::1` and rejects anything else (`0.0.0.0`, a network IP, `*`, `+`).
- `SpanishProblemDetailsTests` calls `SpanishProblemDetails.Customize` directly with a hand-built `ProblemDetailsContext`, confirming it translates the `Title` based on the status code and converts a `ValidationProblemDetails.Errors` dictionary's keys to camelCase — no real server needed.
- `UtcDateTimeConvertersTests` calls `ConvertFromProvider` on the two value converters directly, confirming a `Kind=Unspecified` date (what EF Core returns when reading from SQLite) always comes back as `Kind=Utc`.

`HostFilteringTests` is deliberately HTTP-level: it checks that a real request with `Host: evil.example` gets `400` before reaching any controller, and that one with `Host: localhost` still works normally (against `GET /api/expenses`, which now genuinely responds `200`).

`SettingsEndpointsTests` (Phase 2, mini-phase F) covers `GET`/`PUT /api/settings`: that the first read creates the row with its defaults (exercising `GetOrCreateSettingsAsync` along the way, since `WebApiFactory` never seeds it via migration), that `PUT` updates and returns the settings, that spec 4.7's rules reject with `400` (`paymentsPerYear` other than 12/14, 14 payments without exactly 2 extra-pay months marked), and that `PUT` never touches `IsDemo`. Unlike every other HTTP test class, it does **not** use a shared `IClassFixture<WebApiFactory>` — it creates a fresh `WebApiFactory` in its constructor and disposes it in `Dispose()`, one per test. `AppSettings` is a single row with no name/id of its own to isolate a test against (unlike `RecurringExpense`, where each test creates its own with a unique name) — sharing one database across these tests would have made "defaults on the first read" depend on whatever test ran earlier and already changed that same row.

`SummaryEndpointsTests` (Phase 2, mini-phase G) covers `GET /api/summary` at the HTTP level: that an empty database gives an empty summary, that a freshly created, complete expense shows up in the totals and in `byKind`, and that an incomplete one counts separately (`incompleteCount`) without adding to `annualTotal`. For the same reason as `SettingsEndpointsTests` — the summary aggregates **every** expense in the database, so sharing one with other tests would make the result depend on whatever else got created first — it also doesn't use a shared `IClassFixture<WebApiFactory>`.

`FixedTimeProvider` (`FixedTimeProvider.cs`) is a `TimeProvider` that always returns the same instant — shared between `DatabaseMigrationServiceTests` and `WebApiFactory` since Phase 2 mini-phase E (it used to live as a nested class inside the former only; it moved to its own file once a second place needed it). `WebApiFactory` replaces the real `TimeProvider.System` with one of these, pinned to `WebApiFactory.Today` (`2026-06-15`), so `RecurringExpensesEndpointsTests`'s calculated-field tests can build expenses with dates relative to a known "today" instead of depending on the real clock of whatever machine runs the tests.

---

## ✅ Suggested Test Sequence

This mirrors the flow already verified while building the API — a good order to click through manually, copying each `id` from one response into the next request:

1. `POST /api/expenses` with `{ "name": "Netflix", "kind": "Subscription", "amount": 15.99 }` → expect `201`, with `isIncomplete: true` (missing `anchorDate`).
2. `GET /api/expenses/{id}` with the id from step 1. Expect `200`, `charges: []`, `priceHistory: []`.
3. `GET /api/expenses` (no params) → expect `200`; this expense should appear (the default `status` is `active`).
4. `PUT /api/expenses/{id}` adding `"anchorDate": "2026-01-15"` and `"startDate": "2026-01-15"`, same `amount`. Expect `200`, now `isIncomplete: false`. `GET /api/expenses/{id}` again → `priceHistory` is still empty (the amount didn't change).
5. `PUT /api/expenses/{id}` again, changing only `amount` to `17.99`. Expect `200`. `GET /api/expenses/{id}` → `priceHistory` now has **one** record, `17.99`/`15.99`.
6. `POST /api/expenses` with `"kind": 999` (not a defined value). Expect `400`.
7. `POST /api/expenses` with `"name": ""`. Expect `400`.
8. `POST /api/expenses/{id}/charges` with `{ "date": "2026-11-26", "amount": 17.99 }` → expect `201`. `GET /api/expenses/{id}` → `charges` now has one element.
9. `DELETE /api/expenses/{id}/charges/{chargeId}` with the id from step 8 → expect `204`. `GET /api/expenses/{id}` → `charges` empty again.
10. `POST /api/expenses/{id}/status` with `{ "status": "Paused" }` → expect `200`.
11. `POST /api/expenses/{id}/status` again with the **same** status → expect `400`.
12. `GET /api/expenses` (no params) → expect `200`; this expense should **no longer** appear (it's `Paused`, the default filter is `active`).
13. `GET /api/expenses?status=all` → expect `200`; it should appear here.
14. `GET /api/expenses/999999` (an id that doesn't exist). Expect `404`.
15. `DELETE /api/expenses/{id}`. Expect `204`.
16. `GET /api/expenses/{id}` again. Expect `404` — the deletion also took `charges`/`priceHistory` with it (cascade), though that's not directly visible without querying the database by hand.

---

<p align="center"><sub>Last updated: 2026-12-16</sub></p>

# 🗺️ Roadmap

🇬🇧 **English** | [🇪🇸 Español](./Roadmap.es.md)

---

> This plan replaces the previous one (card visual identity, frontend scaffold over the `Subscription`/`Category` model). As of 2026-11-21, the reference is the [V1 Specification](../Specification/SpecificationV1.es.md) (Spanish only), which turns the app from a subscription tracker into a tracker for every recurring household expense. The phases below are section 13 of that document.

## 📋 Table of Contents

1. [Status at a Glance](#-status-at-a-glance)
2. [Phase 0 — Base](#-phase-0--base)
3. [Phase 1 — Data Model & Migration](#-phase-1--data-model--migration)
4. [Phase 2 — Calendar & Calculation Engine](#-phase-2--calendar--calculation-engine)
5. [Phase 3 — Catalog](#-phase-3--catalog)
6. [Phase 4 — Importer](#-phase-4--importer)
7. [Phase 5 — ICS Calendar](#-phase-5--ics-calendar)
8. [Phase 6 — Backup & Wallos](#-phase-6--backup--wallos)
9. [Phase 7 — Demo Mode](#-phase-7--demo-mode)
10. [Phase 8 — Frontend](#-phase-8--frontend)
11. [Decisions Already Made](#-decisions-already-made)

---

## 🚦 Status at a Glance

| Phase | What | Status |
|---|---|---|
| 0 | Base: license/CLA, SPDX headers, DB location, startup security, `TimeProvider`, Spanish messages | ✅ Done |
| 1 | Data model & migration: `RecurringExpense`, `ChargeRecord`, new enums, end of `Category` | ✅ Done |
| 2 | Calendar & calculation engine: summary, forecast, payday, savings bucket, cancellation deadline | ✅ Done |
| 3 | Catalog of ~33 Spanish services | ✅ Done |
| 4 | Bank statement importer (Excel/CSV) | ✅ Done |
| 5 | ICS calendar | ✅ Done |
| 6 | Backup (own JSON format) and Wallos import | ✅ Done |
| 7 | Demo mode | ✅ Done |
| 8 | Frontend (the prototype's 7 screens + the undesigned minimum) | 🔲 Not started |

---

## 🧱 Phase 0 — Base

- [x] `LICENSE` (AGPL-3.0), `CLA.md`, `CONTRIBUTING.md` at the repo root; license section in the README; `THIRD-PARTY-NOTICES.md`.
- [x] SPDX header (`SPDX-License-Identifier` + `Copyright`) on all 42 existing `.cs` files.
- [x] Configurable database location (`%AppData%/SubscriptionManager/data.db`) + automatic backup before each migration (keeping the 10 most recent). Pending migrations apply themselves on startup.
- [x] Listen only on `127.0.0.1` (the app refuses to start otherwise), validate the `Host` header (`400` on anything else), 10MB upload limit. CORS is deferred to Phase 8, once a real frontend exists to configure it against.
- [x] Injected `TimeProvider` at the one place "today" actually decides something right now (`DatabaseMigrationService`, for the backup timestamp); `ProblemDetails`, controller, and domain-validation messages now in plain Spanish.

## 🧩 Phase 1 — Data Model & Migration

**Done.** Covers points 1-4 of the spec's section 2.1:

- [x] New enums: `ExpenseKind`, `ExpenseStatus`, `IntervalUnit`, `AmountMode`, `NoticeUnit`, `ChargeSource` (`Domain/enum/`), stored as text in the database.
- [x] New entities: `RecurringExpense` (replaces `Subscription`), `ChargeRecord`, `ImportProfile`, `AppSettings` — with their constructor, validation and full behavior methods (`RecurringExpense.ChangeAmount` included).
- [x] The 4 new entities' Fluent API `Configuration` classes (`Infrastructure/Persistence/Configurations/`) — decimal precision, lengths, unique indexes, relationships.
- [x] Removal of `Subscription`/`Category` (replaced by `ExpenseKind`) and of `BillingCycle`/`SubscriptionStatus`, along with their controllers, DTOs and tests; `PriceHistory` moved to `RecurringExpenseId`; the 4 new `DbSet`s on the `DbContext`.
- [x] EF Core migration (`ConvertToRecurringExpense`) converting the existing data (`BillingCycle`→interval, `Status`, dates, category→`Description`, default colors/icons) and seeding the `AppSettings` row — hand-written, not what EF Core would have generated on its own (which would have dropped the data). Verified with a test that seeds the old schema with real rows and checks the conversion.
- [x] Expense CRUD, status changes, manual charges: `RecurringExpensesController` at `/api/expenses` (`GET`, `GET /{id}`, `POST`, `PUT`, `POST /{id}/status`, `DELETE`, `POST`/`DELETE /{id}/charges/{chargeId}`). Without spec 7.1's calculated fields (`nextChargeDate`, `cycleProgress`...) — those are Phase 2.

## 🧮 Phase 2 — Calendar & Calculation Engine

**Done.** Covers points 5-8 (spec section 5), split into mini-phases — each depended on the previous one:

- [x] **A — Charge dates** (spec 5.1): `Calculation/ChargeCycleCalculator.cs`, a pure calculation service (no EF Core, no DI — "today" is a plain parameter). Computes `nextChargeDate`/`previousChargeDate`/`daysUntilNextCharge`/`cycleDays`/`cycleProgress` for the card's ring, always from `AnchorDate` (never accumulating over the previous charge, so a month-end/Feb 29 clip never carries over). Only applies the `ActiveMonths` filter (not `StartDate`/`EndDate`/`TrialEndDate`, exactly as spec 5.1 asks for this specific pair). See [Calculation.es.md](../CodeGuide/Calculation.es.md).
- [x] **B — Estimated amount + annual/monthly cost** (5.2, 5.3): `Calculation/EstimatedChargeCalculator.cs` and `ExpenseCostCalculator.cs`. Reuses the `chargesPerYear` formula that already existed (now `internal`) inside `RecurringExpense.cs`, instead of duplicating it.
- [x] **C — Cancellation deadline + upcoming events** (5.4, 5.5): `Calculation/CancellationDeadlineCalculator.cs` and `UpcomingEventCalculator.cs`. Both needed the full future-charges series spec 5.1 describes (`RecurringExpenseOccurrences.cs`, with every filter) — mini-phase A had only built the reduced pair for the card's ring. The arithmetic both share (`AnchorDate + k × interval`) was extracted into `OccurrenceMath.cs` to avoid duplicating it.
- [x] **D — Price change + total paid** (5.6): `Calculation/ExpensePriceInfoCalculator.cs`, returning `PriceChange`/`PricePoint`/`ExpensePriceInfo`. `PriceHistory` gained a second, `internal`-only constructor that lets tests pin `ChangedAt` to an exact date, to test the "last 12 months" rule without depending on the real clock.
- [x] **E — Wire it all into the expenses API**: spec 7.1's calculated fields on `GET /api/expenses`/`GET /api/expenses/{id}`, and `POST /api/expenses/preview`. `RecurringExpensesController` gains a `TimeProvider` (predicted since Phase 0). `RecurringExpenseResponse`/`RecurringExpenseDetailResponse` switch from positional to `required`/`init` properties, given the field count. Along the way, a real gap was found and fixed: the API was serializing enums as numbers (`"status": 0`) instead of text (`"status": "Active"`, which the spec and the docs already assumed) — added a global `JsonStringEnumConverter` in `Program.cs`.
- [x] **F — Settings**: `GET`/`PUT /api/settings` (`SettingsController`), spec 4.7. `GET` creates the row with its defaults if it doesn't exist yet (a test database, created via `EnsureCreated()`, never goes through the `INSERT` Phase 1's migration seeds it with).
- [x] **G — Summary** (5.7): `GET /api/summary` (`SummaryController`), with `Calculation/ExpensesSummaryCalculator.cs`. Along the way, amount rounding moved out of `RecurringExpensesController` into `Controllers/ApiRounding.cs` (shared by both controllers), fixing a real gap from mini-phase E: amounts inside `UpcomingEvent` were coming back unrounded.
- [x] **H — Forecast, payday and savings bucket** (5.8, 5.9): `GET /api/forecast?days=90` (`ForecastController`), with `Calculation/ForecastCalculator.cs`. `RecurringExpenseOccurrences` gains `PreviousOccurrence` (the last charge on or before a date, walking the same series backward) — needed for `shouldHaveSaved`; the four-filter check (active months, `StartDate`, `EndDate`, `TrialEndDate`) was extracted into a method shared by both directions.

## 📚 Phase 3 — Catalog

**Done.** Embedded catalog of ~33 Spanish services (section 10), with bank-statement recognition patterns and defaults. The actual recognition algorithm against real bank concepts (`bankPatterns`/`kindHints`, section 9.6) is out of scope — that's the importer, Phase 4; here the catalog just stores them.

- [x] **A — Embedded catalog**: `Catalog/catalog.es.json` (33 items + `kindHints`, sections 10.1-10.3), a C# model (`CatalogItem`/`CatalogKindHint`/`CatalogDocument`), `CatalogService` (`Singleton`) loads it once at startup. A real snag along the way: the `.es.` in the filename tripped MSBuild's culture-satellite convention (`WithCulture="false"` in the `.csproj` fixes it) — see [Catalog.es.md](../CodeGuide/Catalog.es.md) (Spanish only).
- [x] **B — Endpoints**: `GET /api/catalog?q=` (search by name/alias, case/accent-insensitive, max 10) and `GET /api/catalog/{id}` (section 7.3), with `CatalogController` and `CatalogService.Search`/`FindById`. Returns `CatalogItem` directly, with no DTO of its own — nothing to round, nothing from EF Core to hide.
- [x] **C — `catalogId` on `POST /api/expenses`**: catalog defaults for whichever fields are missing (section 10.4). `Name`/`Kind`/`IntervalCount`/`IntervalUnit`/`AmountMode` become nullable on `RecurringExpenseCreateRequest`, to tell "wasn't sent" apart from "was sent with the same value as the default" — without a `catalogId`, behavior is unchanged. Along the way, a completely absent name (not just a blank one) now gets the domain's own Spanish error message instead of ASP.NET Core's automatic English one.

## 🏦 Phase 4 — Importer

Done. Excel/CSV reading, header and column detection, normalization, recurring-charge detection, import sessions and commit (section 9, section 7.4's endpoints) — the biggest phase so far, split into 8 mini-phases, each building on the previous one:

- [x] **A — Reading into a grid** (9.2): `.xlsx`/`.xls` (ExcelDataReader) and `.csv` (CsvHelper 33.1.0 — 34.x rewrote its API) into a cell grid (`Import/SpreadsheetReader.cs`), format detection by content (not extension), CSV encoding/separator, 10MB/50,000-row limits. `AssemblyInit.cs` registers `CodePagesEncodingProvider` (needed for Windows-1252) via a module initializer, not a line in `Program.cs` — so it also works in pure unit tests, which never run `Main`. See [Import.es.md](../CodeGuide/Import.es.md) (Spanish only).
- [x] **B — Date and amount parsing** (9.5's core): `Import/DateParsing.cs` and `AmountParsing.cs`, pure functions (date formats, Excel serial numbers, per-column day/month ambiguity, amount formats, per-column decimal separator turned into a voting system) — an I/O-free calculation engine, like `Calculation/`. Amount parsing delegates to `decimal.TryParse` with a tailored `NumberStyles`/`NumberFormatInfo` instead of hand-rolled sign/parentheses/thousands logic.
- [x] **C — Header and column assignment** (9.3, 9.4): `Import/HeaderDetection.cs` scores the first 30 rows (text-majority, synonyms, stable columns below) and picks the header, or reports "no header"; `Import/ColumnDetection.cs` assigns date/amount/balance/debit-credit/sign/concept by content (balance told apart from amount by the `balance[i] ≈ balance[i-1]+amount[i]` relation, tried in both row-order directions), with `Import/ColumnSynonyms.cs`'s synonyms only ever used to break ties, and the exact `High`/`Low` confidence model from 9.4. `Import/HeaderSignature.cs` computes the SHA-256 signature `ImportProfile` requires (already existed since Phase 1); `Import/SavedImportProfiles.cs` is the pure bridge to already-saved profiles — no `DbContext`, that real wiring is left for mini-phase G.
- [x] **D — Normalizing rows into movements** (the rest of 9.5): `Import/MovementNormalization.cs` turns each row (already carrying its `ColumnMapping`) into a `Movement`, computing the amount per the three possible shapes (a single signed column, credit-minus-debit, or a separate sign column via the new `Import/SignTokens.cs`, extracted out of `ColumnDetection`), and counting empty/no-valid-date/no-amount/totals-or-balance rows into `skippedRows`. `Deduplicate` merges identical movements (same date, amount and normalized concept) across a session's files — called once, at the end, not inside each file's own normalization.
- [x] **E — Recurring-charge detection** (9.6) — the biggest piece, split into 5 sub-steps:
  - [x] E1 — Normalize the concept for grouping (uppercase, accents stripped, references/masks/dates removed, one common prefix stripped) and group charges by that identical normalized concept: `Import/ConceptGrouping.cs`. `Import/TextNormalization.cs` gained `StripAccents`/`CollapseWhitespace` as their own methods, reused here in uppercase instead of `Normalize`'s lowercase.
  - [x] E2 — Split each group into series (day-of-month ±3, fixed amount ±1%/variable to the closest mean): `Import/SeriesSplitting.cs`. Charge density per calendar month (not the gap between charges) decides whether splitting is needed — it tells a weekly service apart from two interleaved monthly ones, which gaps alone would confuse.
  - [x] E3 — Classify each series: interval from the median of days, regularity, amount mode, `High`/`Medium`/"probably not fixed expenses" bucket confidence: `Import/SeriesClassification.cs`. Still without a catalog — the two catalog-dependent confidence bumps (`High` with 2+ charges, `Medium` with a single charge) are added in E4.
  - [x] E4 — Catalog: `bankPattern` (longest pattern wins), `kindHints`, the electricity/gas case, merging groups that match the same catalog element and together form a regular series: `Import/CatalogMatching.cs` (matching + the confidence bump to `High`) and `Import/SeriesMerging.cs` (merging). Merging isn't decided with a direct regularity check, but by feeding the combined charges back through `SeriesSplitting` — two genuinely different services (e.g. two Apple subscriptions on different days) can look "regular" once combined, but `SeriesSplitting` splits them right back apart.
  - [x] E5 — Special cases (a single annual charge, 2 charges with no fitting interval, transfers) and assembling each final proposal (`detectionId`, name/kind/color/icon, amount, `anchorDate`, confidence, `movements`, `catalogId`): `Import/RecurringChargeDetection.cs`. Transfers needed no code at all — `ConceptGrouping` already treats them as just another common prefix. `SeriesClassification.MedianGapDays` (added on top of what E3 already had) gives the "probably not fixed expenses" bucket an informational day-based interval when content fits no named bucket.
- [x] **F — Suggested annual expenses** (9.7): `Import/AnnualSuggestions.cs`. With less than 13 months of movements, suggests the catalog's `suggestIfMissing` items that weren't detected.
- [x] **G — Sessions and analysis endpoints** (9.9, 7.4) — split into 5 sub-steps:
  - [x] G1 — In-memory session: `Import/FileAnalysis.cs` (pure composition root: reading + sheet selection + header/columns with a real `ImportProfile` + movements) and the new `Imports/` folder (`ImportedFile`, `ImportSession`, `ImportSessionStore` over `IMemoryCache`, 30-minute sliding expiration). Along the way, fixed a real bug in `ColumnDetection` (a completely blank row penalized the amount column exactly like a half-filled debit/credit one). No endpoints yet.
  - [x] G2 — `POST /api/imports` and `POST /api/imports/{id}/files`: upload a file, create or extend the session, return spec 7.4's response. Includes the shared expired-session 404: `Controllers/ImportsController.cs`, new DTOs in `DTO/` (`ImportSessionResponse`, `ImportedFileResponse`, `ImportColumnMappingResponse`, `MovementResponse`).
  - [x] G3 — `PUT /api/imports/{id}/files/{fileId}/mapping`: manually correct the column mapping or the sheet and re-analyze. `FileAnalysis.Analyze` derives the decimal separator from content when a manual `mapping` doesn't supply one; the sheet stays as-is unless explicitly corrected, never picked again on its own.
  - [x] G4 — `GET /api/imports/{id}/detections`: the whole of spec 9.6/9.7 over the entire session's movements: `Import/SessionDetection.cs`. Wiring it for real surfaced two genuine gaps from E4/E5, now fixed: `SeriesMerging.MergeByCatalog` was losing the `CatalogItem` of series that never merged (it now always returns it, merged or not); and the single-annual-charge special case required a concrete `CatalogItem`, when most real-catalog insurance items only ever match through a `kindHint` (it now also accepts an annual `kindHint`).
  - [x] G5 — `DELETE /api/imports/{id}`: cancels and deletes the session. The controller's shortest endpoint — `sessions.Remove(id)` over `IMemoryCache`, no transaction and no other resource to release. This closes out mini-fase G entirely.
- [x] **H — Commit** (9.8) — split into 3 sub-steps, closing Phase 4 entirely:
  - [x] H1 — `POST /api/imports/{id}/commit`: creates a `RecurringExpense` and its `ChargeRecord`s for each accepted detection, inside a transaction (the project's first), and deletes the session when done. Still no merging with an existing expense, and no `priceChangeCandidates`. `Import/ChargeDedupKey.cs` computes each charge's deduplication key.
  - [x] H2 — Merging with an existing expense by `catalogId` or by the same name and kind (`FindExistingExpenseAsync`): adds only the new charges instead of duplicating the expense (`AddNewChargesAsync`, skipping ones that already exist by `DedupKey`), and reports `priceChangeCandidates` for `Fixed` expenses whose newly imported amount differs from the current one — without changing it; the normal `PUT` does that if the user agrees. `ImportsCommitEndpointTests` moved to a fresh `WebApiFactory` per test (no shared `IClassFixture`), since merging by catalogId/name+kind now depends on which expenses already exist in the database.
  - [x] H3 — Accepts the checked annual suggestions' `catalogId`s (`AcceptedAnnualCatalogIds`, a new body field): creates one incomplete expense per id with the catalog's own defaults (`NewExpenseFromCatalog`), with no `amount` and no `anchorDate`, exactly like a manual addition via `POST /api/expenses` — it doesn't even check whether an expense with that `catalogId` already exists, since a manual addition doesn't either (no unique index on `CatalogId`). An unknown `catalogId` is ignored without an error.

## 📅 Phase 5 — ICS Calendar

Done. `.ics` generator with charges, deadlines, and reminders (section 11.3), split into 4 sub-steps:

- [x] **A — Pure RFC 5545 formatting**: `Calendar/IcsFormatting.cs`. Escapes `\`, `;`, `,` and line breaks (the backslash first, so it doesn't double-escape the backslashes the other escapes introduce) and folds a content line to 75 octets — measured in UTF-8 bytes, not `string.Length` — without splitting a multi-byte character in half. Doesn't add the final CRLF of each physical line; that's the whole document's assembly step's job (mini-phase C).
- [x] **B — Event builders**: `Calendar/IcsEventBuilder.cs`. `BuildCharge` assembles a future charge's VEVENT (with "≈" right before the amount when it's an estimate); `BuildUpcomingEvent` assembles the one for Phase 2's four `Calculation/UpcomingEventCalculator` kinds (deadline, promo/trial/commitment end) — only the deadline carries a DESCRIPTION, since it's the only one the spec gives exact wording for. Neither recomputes any date: both receive dates already computed by `RecurringExpenseOccurrences`/`UpcomingEventCalculator`. The VALARM's trigger (`BuildTrigger`) translates days+hour of notice into a duration relative to the event's own midnight, reproducing the spec's own worked example (7 days at 9:00 → `TRIGGER:-P6DT15H`).
- [x] **C — Calendar assembly**: `Calendar/IcsCalendarBuilder.cs`. One single method serves both "every expense" and "a single one" (mini-phase D) — the difference is only how many items the list it receives has. A 12-month window via `DateOnly.AddMonths(12)`, not a fixed day count. `Calculation/UpcomingEventCalculator` gained an optional `horizon` parameter (defaulting to `today+90`, as always) so this assembly could ask it for the same four-event-kind logic with the 12-month window, without duplicating it — its earlier callers (summary, expense detail) didn't change.
- [x] **D — Endpoints**, closing Phase 5 entirely: `GET /api/calendar.ics` (`CalendarController.cs`, new — "the full calendar" doesn't belong to any existing resource) and `GET /api/expenses/{id}/calendar.ics` (`RecurringExpensesController.GetCalendar`, alongside that resource's other endpoints). Both call the same `IcsCalendarBuilder.Build` — only how many expenses the list holds changes; `File(bytes, "text/calendar; charset=utf-8", "subscription-manager.ics")` lets ASP.NET Core set `Content-Type` and `Content-Disposition: attachment` without building them by hand.

## 💾 Phase 6 — Backup & Wallos

Done. Export/restore of the own JSON backup, and import from Wallos (sections 11.1 and 11.2), split into 4 sub-steps:

- [x] **A — Export the backup**: `Backup/BackupDocument.cs`/`BackupBuilder.cs` (pure, no database access) assemble the whole backup — settings, each expense with all its own fields and its charges/price history nested underneath, saved import profiles — excluding anything `IsDemo`. No Phase 2 calculated field travels in the backup, on purpose: a backup restored later should recompute them fresh, not resurrect the ones from export time. `GET /api/backup` (`BackupController.cs`, new) downloads it as a dated `.json` file (`subscription-manager-2026-11-20.json`), serialized by hand with the same JSON conventions (camelCase, enums as their member name) the rest of the API already uses — injected via `IOptions<Microsoft.AspNetCore.Mvc.JsonOptions>`, not rebuilt separately.
- [x] **B — Restore the backup**: `POST /api/backup/restore` (multipart). Validates `format`/`version` before any side effect; forces a `PRAGMA wal_checkpoint(FULL)` and backs up the `.db` to `backups/` (`DatabaseMigrationService.BackUpNow`, extracted from startup and now public, reused as-is); inside a transaction, `ExecuteDeleteAsync` per table (children before parents) and reloads every row from the backup — rows get fresh ids, but `PriceHistory.ChangedAt` is restored exactly (its `internal` constructor, since it's real data for spec 5.6's 12-month cutoff, not bookkeeping); each expense's status is restored via `ChangeStatus` when it isn't `Active` (the constructor always starts there). If anything fails, the transaction rolls itself back and nothing changes.
- [x] **C — Wallos mapping engine**: `Wallos/*.cs`. `WallosJsonParsing` flattens Wallos's two formats (human-readable or database-row keys, case-insensitive, a bare array or one wrapped in `subscriptions`) into a single `WallosRawSubscription`; `WallosAmountMapping`/`WallosCycleMapping`/`WallosDateParsing`/`WallosStatusMapping`/`WallosKindMapping` each resolve one field, with its own warning when something isn't recognized (a non-EUR currency, an unrecognized cycle); `WallosKindMapping` matches by catalog name/alias with an **exact** match (not a substring one, unlike `CatalogService.Search`), falling back to Wallos's own category otherwise. `WallosImportMapping.ParseAndMap` ties it all together — the one function mini-phase D will need to call. Still pending before Phase 6 as a whole can close: verifying the mapping against a real file exported from an actual Wallos instance (synthetic fixtures until then, the same call already made for Phase 4's bank statements).
- [x] **D — Wallos endpoints**, closing Phase 6 entirely: `POST /api/import/wallos/preview` (uploads the file, `multipart/form-data`, same as the project's other two upload endpoints; returns the candidates with their warnings, nothing saved) and `POST /api/import/wallos/commit` (creates one expense per chosen candidate, always `AmountMode.Fixed`, inside a transaction — no session between the two calls, no `ChargeRecord` ever created, and no merging with an already-existing expense, since spec 11.2 asks for neither). Still pending, though nothing is blocked on it: verifying mini-phase C's mapping against a real Wallos export.

## 🎭 Phase 7 — Demo Mode

Done. Demo mode using the test dataset, with dates shifted to "today" (section 11.4), split into 3 sub-steps:

- [x] **A — The dataset with shifted dates**: `Demo/DemoDataset.cs` (pure) builds section 6's 14 expenses — the same dataset, doing double duty as the engine's test data and the demo's — with color/icon/`catalogId` from the real catalog, and every date (reference, promo end, historical charges, price change) shifted by the difference between "today" and the dataset's own fixed 2026-11-20. `Demo/DemoSeeder.cs` actually persists it (one `SaveChangesAsync` per expense before building its charges, same as every other commit in the project; `ChargeSource.Demo`, reserved since Phase 1 and unused until now). Validated figure by figure against section 6's entire "expected results" table, reusing Phase 2/3's real calculators — all 15 checks passed on the first try, the strongest acceptance test the project has had so far.
- [x] **B — The two endpoints**: `POST /api/demo` (`409 Conflict` if an expense already exists — the first use of that code in the whole project, with its own new translation in `SpanishProblemDetails`; otherwise seeds the dataset and calls a new `AppSettings.EnableDemo()`) and `DELETE /api/demo` (deletes `RecurringExpenses.Where(IsDemo)` — no second `ChargeRecord` delete, the schema's real `ON DELETE CASCADE` already handles it; a new `AppSettings.DisableDemo()` genuinely resets every field to its default, not just the ones `EnableDemo` had changed).
- [x] **C — Propagating `IsDemo` to whatever the user creates while the demo lasts**, closing Phase 7 entirely: a new `SubscriptionManagerDbContextExtensions.IsDemoActiveAsync()` asks "is the demo active?" once per request; `RecurringExpensesController` (`Create`, `RegisterCharge`), `ImportsController.Commit` (the non-merged expense, `AddNewChargesAsync`, the accepted annual suggestions) and `WallosImportController.Commit` pass it to every `RecurringExpense`/`ChargeRecord` they create. No merge-by-catalogId/name+kind path needed any change: with the demo active, every already-existing expense is, by construction, a demo one.

## 🖥 Phase 8 — Frontend

In progress. The prototype's 7 screens (Welcome, Import, Your Picture, Summary, Detail, Forecast, New Expense) plus what isn't drawn (settings menu, paused/incomplete expenses, demo banner). The [Dashboard design](../Design/Dashboard.es.md) gets adapted here with section 12.3's changes (Expense instead of Subscription, engraving by type instead of by category, etc.) — not discarded. Split into 9 sub-steps: **A** foundations, **B** through **H** the 7 screens in section 13's exact order (Summary, Detail, New Expense/Edit, Forecast, Import, Your Picture, Welcome), **I** section 12.2's minimum.

- [x] **A — Foundations**: React 19 + Vite 8 + TypeScript 7 (`npm create vite@latest`), plain CSS (no Tailwind) and GSAP — no animation library with its own abstraction layer, the same call the rest of the project has made against dependencies that aren't needed. `src/styles/tokens.css` holds the "medianoche" theme's design tokens (the only one shipping in v1 — the other three from `Dashboard.es.md` stay documented but unwired), `src/styles/global.css` the reset and shared utilities (`.tabular-nums`, `.label`, a `prefers-reduced-motion` animation lockdown as a safety net alongside the `gsap.matchMedia()` each component will add). Both typefaces (Fraunces, Geist) are self-hosted via npm packages (`@fontsource-variable/fraunces`, `geist`) instead of a Google Fonts link — section 14 requires the app make no outbound network request, and a font CDN would break that on every screen's first paint. `src/api/` is the typed client against the whole of `docs/Api/Api.es.md` (a plain `fetch` wrapper, no library, with an `ApiError` aware of the backend's Spanish `ProblemDetails`/`ValidationProblemDetails`) and `src/routes/` carries one empty component per screen with basic routing already wired (`react-router` 7). On the backend, `Program.cs` gains a CORS policy (`AddCors`/`UseCors`, `Development` only) for Vite's dev server origin (`http://localhost:5173`) — deliberately deferred since Phase 0, until a real frontend existed to configure it against.
- **B — Summary screen** (`Dashboard.es.md` + section 12.3), split into 3 sub-steps:
  - [x] B1 — Screen foundations: `lib/format.ts` (Spanish-style amounts via `Intl.NumberFormat('de-DE', ...)` plus a hand-appended ` €` — `es-ES` skips the thousands dot on 4-digit numbers, the exact snag `Dashboard.es.md` §2 already warned about — and a short date, "mié 18 nov"), `lib/easing.ts` (the design's exact `cubic-bezier` curves, registered as GSAP `CustomEase`s — free now that Webflow opened up every paid plugin), `lib/upcomingEvents.ts` (section 5.5's exact per-event-type text, written to be reused by Detail's deadline panel too). `components/Header.tsx` (Summary/Forecast nav, no Subscriptions/Categories per 12.3), `components/PeriodToggle.tsx` (the sliding pill) and `components/AnimatedAmount.tsx` (the counter, writing straight to the DOM instead of through React state — a callback ref that never enters React's tree, so the reconciler never fights GSAP's direct writes) are already reusable from any other screen. `routes/Summary.tsx` calls `GET /api/summary` and renders the animated total, the three stats (active/next 30 days/to set aside) and "What's coming up soon" — the chart and the wallet are B2/B3.
  - [ ] B2 — "By expense type" chart (the two-ring SVG donut).
  - [ ] B3 — Card wallet (stack, engraving by type, 3D flip, mouse tilt).

---

## ✅ Decisions Already Made

- **One branch per phase**: each phase (`fase-0-base`, `fase-1-modelo`, ...) merges to `main` on completion, to protect the `v0.1.0` tag while the rewrite is underway.
- **No name uniqueness on `RecurringExpense`**: more than one expense can share the same name.
- **The 7-screen prototype** is consulted once Phase 8 is reached, not before.
- **Real bank statements and Wallos JSON**: added as fixtures once Manuel provides them; Phases 4 and 6 start with synthetic fixtures.
- **Reference docs stay factual**: `Api.md`/`Database.md` only describe what's implemented; this file documents the plan.

---

<p align="center"><sub>Last updated: 2026-12-25 (Phase 8, mini-phase B1)</sub></p>

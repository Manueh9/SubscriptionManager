# 🧪 Manual API Testing Guide

🇬🇧 **English** | [🇪🇸 Español](./Testing.es.md)

> How to manually exercise the endpoints described in the [API Reference](../Api/Api.en.md), either with an `.http` file or with a tool like Bruno/Postman/Insomnia.
>
> **Status (Phase 1, in progress)**: the old controllers (`Categories`, `Subscriptions`, `PriceHistories`, `Expenses`) were deleted in mini-phase 2, along with the `.http` files that exercised them. The API has no endpoints today — options A/B and the suggested sequence below are on hold until the new `RecurringExpense`/`ChargeRecord` controllers exist (next mini-phase). The only thing that can genuinely be tested today is that the server starts and filters `Host` correctly.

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

**Pending.** The two `.http` files that existed (`SubscriptionManager.API.http`, `...UpcomingRenewals.http`) were deleted along with the old controllers. They'll be rebuilt against the new endpoints in the next mini-phase.

---

## 📮 Option B — Bruno / Postman / Insomnia

There's no exported collection yet, so you build requests manually:

1. Create a new request.
2. Set the method (`GET`/`POST`/`PUT`/`DELETE`) and URL.
3. For `POST`/`PUT`, add a header `Content-Type: application/json` and paste the JSON body (see examples in the [API Reference](../Api/Api.en.md) — pending an update to the new endpoints).
4. Send, and check the status code against what's documented there.

With no real endpoints yet, there's no concrete example to give — one will be added once the `RecurringExpense` controllers exist.

---

## 🤖 Option C — Automated Tests

`backend/tests/SubscriptionManager.API.Tests` is an xUnit project. From `backend/tests/SubscriptionManager.API.Tests`:

```
dotnet test
```

With no controllers yet, there's currently **no business-level HTTP test** — what's left is infrastructure testing (startup, exception handling, persistence) plus pure unit tests for Phase 1's 4 new entities, all with no server or real database:

- `RecurringExpenseTests` covers the entity's constructor: the defaults (color/icon by `Kind`, `RemindBeforeCharge` computed from charges per year), when an expense counts as incomplete (`IsIncomplete`/`MissingFields`), every validation rule (`IntervalCount` range, `ActiveMonths` with a yearly unit, `AmountMax < AmountMin`, a notice period missing its pair, an invalid color/icon...), and its three behavior methods (`ChangeStatus`, `ChangeAmount` — with its `PriceHistory` — and `UpdateDetails`, confirming the latter leaves the amount family and `Status` untouched).
- `ChargeRecordTests` covers `ChargeRecord`'s constructor: that it takes the id from the `RecurringExpense` it's given, that `BankConcept`/`DedupKey` are stored when provided, and the three rejections (a non-positive `Amount`, an over-long `BankConcept`/`DedupKey`). Being immutable, there's no update method to test.
- `ImportProfileTests` covers `ImportProfile`: that `LastUsedAt` starts equal to `CreatedAt` and that `MarkUsed()` only moves the latter, that it accepts `AmountColumn` or the `DebitColumn`/`CreditColumn` pair but rejects every other combination (neither, only one of debit/credit, or both systems at once), that the header signature must be a valid SHA-256 hash, and that `DateFormat`/`DecimalSeparator` only accept the values the importer can actually recognize.
- `AppSettingsTests` covers `AppSettings`: the defaults (including the June-and-December extra-pay-months mask), that `UpdateSettings` changes the settings but never `IsDemo`, and the range rules (`PaydayDay`, `PaymentsPerYear` only 12 or 14, extra pay months with exactly 2 months when it's 14, `ReminderDaysBefore`, `ReminderHour`).
- `DbUpdateExceptionHandlerTests` calls the handler directly with a crafted `DbUpdateException`, confirming it claims a real `SQLITE_CONSTRAINT` violation (`409`) but leaves a transient error like a locked database unhandled (so it still surfaces as `500`).
- `TrySaveChangesTests` exercises the controllers' shared save helper against a real in-memory SQLite database (no HTTP), using `ImportProfile.HeaderSignature` (its one unique index today) to confirm SQLite genuinely reports a duplicate as a constraint violation — the assumption the helper rests on.
- `DatabaseMigrationServiceTests` freezes a real database (in a temp folder) on the first migration only, to confirm that starting up with a pending migration backs up the file before migrating and keeps only the 10 most recent backups — and that nothing happens when no migration is pending. Incidentally (not its original purpose), it's the only test that calls `Database.Migrate()` for real — which is why it's the one that caught, during Phase 1, that adding the new `Configuration` classes with no migration to match made EF Core refuse to start (`PendingModelChangesWarning`); the HTTP tests never noticed, since they use `EnsureCreated()` instead of migrations (see `WebApiFactory.cs`).
- `ConvertToRecurringExpenseMigrationTests` tests Phase 1's real migration (`Migrations/20261216032503_ConvertToRecurringExpense.cs`) — the one that actually converts the data, not the one EF Core would have generated on its own (which would have dropped everything). It leaves a database on the last pre-Phase-1 migration, inserts rows with raw SQL (there's no `Category`/`Subscription` C# class left to construct them with), migrates to latest, and checks the result: the old `BillingCycle`/`Status` converted to the new enums, `AnchorDate`/`StartDate` trimmed to date-only, the category's name appended to `Description`, the color/icon/`RemindBeforeCharge` defaults, the `AppSettings` seed row, and that `PriceHistory` still links to the right expense. This test is what caught, in practice and not just on paper, the real `DROP TABLE "Categories"` problem explained in [Persistence.es.md](../CodeGuide/Persistence.es.md) — without real seeded data, it never would have surfaced.
- `StartupSecurityTests` calls `StartupSecurity.EnsureLoopbackOnly` directly with various URLs, confirming it accepts `localhost`/`127.0.0.1`/`::1` and rejects anything else (`0.0.0.0`, a network IP, `*`, `+`).
- `SpanishProblemDetailsTests` calls `SpanishProblemDetails.Customize` directly with a hand-built `ProblemDetailsContext`, confirming it translates the `Title` based on the status code and converts a `ValidationProblemDetails.Errors` dictionary's keys to camelCase — no real server needed.
- `UtcDateTimeConvertersTests` calls `ConvertFromProvider` on the two value converters directly, confirming a `Kind=Unspecified` date (what EF Core returns when reading from SQLite) always comes back as `Kind=Utc`.
- `HostFilteringTests` is deliberately HTTP-level: it checks that a real request with `Host: evil.example` gets `400` before reaching any controller, and that one with `Host: localhost` isn't rejected by that filter (it gets `404` today, since there's no controller at all — the test only confirms host filtering isn't why).

---

## ✅ Suggested Test Sequence

**On hold** until the `RecurringExpense`/`ChargeRecord` controllers exist (next Phase 1 mini-phase). The previous sequence walked through `Categories`/`Subscriptions`/`PriceHistories`/`Expenses`, all now deleted; it'll be rewritten against the new endpoints once they exist.

---

<p align="center"><sub>Last updated: 2026-12-16</sub></p>

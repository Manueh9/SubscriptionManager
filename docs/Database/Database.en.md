# 🗄️ Database Structure

🇬🇧 **English** | [🇪🇸 Español](./Database.es.md)

> Schema of the local SQLite database, generated from the EF Core domain model (see [Project Scope](../ProjectScope/ProjectScope.en.md)).

---

## 📋 Table of Contents

1. [Overview](#-overview)
2. [Entity-Relationship Diagram](#-entity-relationship-diagram)
3. [Tables](#-tables)
4. [Relationships](#-relationships)
5. [Enum Reference](#-enum-reference)

---

## 🔎 Overview

The database is a single local **SQLite** file (`data.db`), managed entirely through **EF Core migrations** — the schema is never hand-edited, it's generated from the C# entities in `Domain/Entities/` and the Fluent API configurations in `Infrastructure/Persistence/Configurations/`.

There are currently five tables: `RecurringExpenses`, `ChargeRecords`, `ImportProfiles`, `AppSettings` and `PriceHistories` — the spec's Phase 1 model, which replaced `Categories`/`Subscriptions` (spec 4.8).

**Location and backups**: by default, the file lives in the user's application-data folder (`%AppData%/SubscriptionManager/data.db` on Windows; `~/Library/Application Support/SubscriptionManager/data.db` on macOS) — configurable via `ConnectionStrings:DefaultConnection` in `appsettings.json` if a different path is needed. On startup, if there are pending migrations and the file already exists, it's first copied to a `backups/` folder next to it (timestamped), keeping only the 10 most recent copies, and only then are migrations applied (`DatabaseMigrationService`).

---

## 🧩 Entity-Relationship Diagram

```mermaid
erDiagram
    RECURRING_EXPENSE ||--o{ CHARGE_RECORD : "has"
    RECURRING_EXPENSE ||--o{ PRICE_HISTORY : "logs changes for"

    RECURRING_EXPENSE {
        int Id PK
        string Name
        string Description
        string Kind
        string Status
        int IntervalCount
        string IntervalUnit
        date AnchorDate
        int ActiveMonths
        date StartDate
        date EndDate
        string AmountMode
        decimal Amount
        decimal AmountMin
        decimal AmountMax
        date CommitmentEndDate
        decimal EarlyCancellationFee
        date PromoEndDate
        decimal PriceAfterPromo
        date TrialEndDate
        int NoticeAmount
        string NoticeUnit
        bool RemindBeforeCharge
        bool RemindBeforeDeadline
        string AccentColor
        string Icon
        string CatalogId
        bool IsDemo
        datetime CreatedAt
        datetime UpdatedAt
    }

    CHARGE_RECORD {
        int Id PK
        int RecurringExpenseId FK
        date Date
        decimal Amount
        string Source
        string BankConcept
        string DedupKey
        bool IsDemo
        datetime CreatedAt
    }

    PRICE_HISTORY {
        int Id PK
        int RecurringExpenseId FK
        decimal OldPrice
        decimal NewPrice
        datetime ChangedAt
    }

    IMPORT_PROFILE {
        int Id PK
        string HeaderSignature
        int DateColumn
        int ConceptColumn
        int AmountColumn
        int DebitColumn
        int CreditColumn
        int SignColumn
        string DateFormat
        char DecimalSeparator
        datetime CreatedAt
        datetime LastUsedAt
    }

    APP_SETTINGS {
        int Id PK
        int PaydayDay
        int PaymentsPerYear
        int ExtraPayMonths
        int ReminderDaysBefore
        int ReminderHour
        bool IsDemo
    }
```

`ImportProfile` and `AppSettings` have no relationship with anything else — they're standalone.

---

## 📑 Tables

### `RecurringExpenses`

| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INTEGER` | PK, auto-increment | Unique identifier. |
| `Name` | `TEXT` | Required, max 100 chars | The expense's name. **No** uniqueness constraint (decided with Manuel, spec 4.3). |
| `Description` | `TEXT` | Optional, max 500 chars | Free-form notes. |
| `Kind` | `TEXT` (enum) | Required | Expense type. See [enum reference](#-enum-reference). |
| `Status` | `TEXT` (enum) | Required | Current status. |
| `IntervalCount` | `INTEGER` | Required, 1-365 | Together with `IntervalUnit`, how often it repeats. |
| `IntervalUnit` | `TEXT` (enum) | Required | The interval's unit. |
| `AnchorDate` | `TEXT` (DateOnly) | Optional | A date there is/will be a charge. `null` ⇒ incomplete expense. |
| `ActiveMonths` | `INTEGER` | Optional | 12-bit mask (bit 0 = January). Only with `IntervalUnit` ≠ `Year`. |
| `StartDate` / `EndDate` | `TEXT` (DateOnly) | Optional | The expense's validity bounds. |
| `AmountMode` | `TEXT` (enum) | Required | `Fixed`/`Variable`/`Approximate`. |
| `Amount` | `TEXT` (decimal, precision 10,2) | Optional | Fixed amount/initial estimate. `null` with `Fixed`/`Variable` ⇒ incomplete. |
| `AmountMin` / `AmountMax` | `TEXT` (decimal, precision 10,2) | Optional | Range, `Approximate` only. |
| `CommitmentEndDate` | `TEXT` (DateOnly) | Optional | End of the commitment period. |
| `EarlyCancellationFee` | `TEXT` (decimal, precision 10,2) | Optional | Penalty for cancelling early. |
| `PromoEndDate` / `PriceAfterPromo` | `TEXT` (DateOnly) / `TEXT` (decimal) | Optional | End of the promo price, and the price after it. |
| `TrialEndDate` | `TEXT` (DateOnly) | Optional | End of the free trial. |
| `NoticeAmount` / `NoticeUnit` | `INTEGER` / `TEXT` (enum) | Optional, both or neither | Notice period required to cancel. |
| `RemindBeforeCharge` / `RemindBeforeDeadline` | `INTEGER` (bool) | Required | ICS calendar reminders (Phase 5). |
| `AccentColor` | `TEXT` | Required, 7 chars | `#RRGGBB`. |
| `Icon` | `TEXT` | Required, max 20 chars | One of the 24 valid keys (spec 4.9). |
| `CatalogId` | `TEXT` | Optional, max 50 chars | Catalog id (Phase 3), if it came from there. |
| `IsDemo` | `INTEGER` (bool) | Required | `true` on demo data (Phase 7). |
| `CreatedAt` / `UpdatedAt` | `TEXT` (DateTime) | Required | UTC timestamps. |

`IsIncomplete`/`MissingFields` are **not columns** — they're computed properties on the entity (`RecurringExpense.cs`), explicitly ignored from the model (`builder.Ignore(...)`).

### `ChargeRecords`

| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INTEGER` | PK, auto-increment | Unique identifier. |
| `RecurringExpenseId` | `INTEGER` | FK → `RecurringExpenses.Id`, `CASCADE` on delete | The expense this charge belongs to. |
| `Date` | `TEXT` (DateOnly) | Required | The charge's date. |
| `Amount` | `TEXT` (decimal, precision 10,2) | Required, > 0 | The real amount charged. |
| `Source` | `TEXT` (enum) | Required | `Manual`/`BankImport`/`WallosImport`/`Demo`. |
| `BankConcept` | `TEXT` | Optional, max 200 chars | The statement's original concept, if imported. |
| `DedupKey` | `TEXT` | Optional, max 64 chars | Imports only. Unique together with `RecurringExpenseId`. |
| `IsDemo` | `INTEGER` (bool) | Required | |
| `CreatedAt` | `TEXT` (DateTime) | Required | |

### `PriceHistories`

| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INTEGER` | PK, auto-increment | Unique identifier. |
| `RecurringExpenseId` | `INTEGER` | FK → `RecurringExpenses.Id`, `CASCADE` on delete | The expense this amount change belongs to. |
| `OldPrice` / `NewPrice` | `TEXT` (decimal, precision 10,2) | Required | Amount before/after the change. |
| `ChangedAt` | `TEXT` (DateTime) | Required | When the change happened (UTC). |

### `ImportProfiles`

| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INTEGER` | PK, auto-increment | Unique identifier. |
| `HeaderSignature` | `TEXT` | Required, max 64, **unique** | SHA-256 hash of the statement's normalized header. |
| `DateColumn` / `ConceptColumn` | `INTEGER` | Required | Column index (0-based). |
| `AmountColumn` / `DebitColumn` / `CreditColumn` / `SignColumn` | `INTEGER` | Optional | Either `AmountColumn`, or the `DebitColumn`+`CreditColumn` pair — never both, never neither. |
| `DateFormat` | `TEXT` | Optional | One of the 6 formats the importer recognizes. |
| `DecimalSeparator` | `TEXT` (char) | Optional | `.` or `,`. |
| `CreatedAt` / `LastUsedAt` | `TEXT` (DateTime) | Required | `LastUsedAt` updates every time the profile is reused. |

### `AppSettings`

**Single row** (`Id = 1`, by application convention, not a database one) — global settings.

| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INTEGER` | PK, auto-increment | Always `1`. |
| `PaydayDay` | `INTEGER` | Optional, 1-31 | Payday of the month. `null` disables payroll-related features. |
| `PaymentsPerYear` | `INTEGER` | Required, 12 or 14 | |
| `ExtraPayMonths` | `INTEGER` | Required | Bit mask, only relevant with 14 payments. |
| `ReminderDaysBefore` | `INTEGER` | Required, 1-30 | ICS reminder lead time. |
| `ReminderHour` | `INTEGER` | Required, 0-23 | Local hour of the reminder. |
| `IsDemo` | `INTEGER` (bool) | Required | |

The payroll amount itself isn't stored — not needed, and sensitive (spec 4.7).

> SQLite has no native `DECIMAL` type: EF Core's Sqlite provider stores `decimal` values as `TEXT` to preserve exact precision (no floating-point rounding). Calendar dates (`DateOnly`) are stored as `TEXT` in `yyyy-MM-dd` format; timestamps (`DateTime`) as full ISO 8601 `TEXT`, always UTC.

---

## 🔗 Relationships

| Relationship | Cardinality | On delete | Why |
|---|---|---|---|
| `RecurringExpense` → `ChargeRecord` | 1 expense → many charges | `CASCADE` | A charge makes no sense without the expense it belongs to. |
| `RecurringExpense` → `PriceHistory` | 1 expense → many history records | `CASCADE` | Same reason — a history record means nothing without its expense. |

`ImportProfile` and `AppSettings` don't participate in any relationship.

---

## 🔢 Enum Reference

Unlike the old model, these six enums are stored as **text**, not numbers (spec 4.2 — configured in `SubscriptionManagerDbContext.ConfigureConventions`). The possible values, as they appear in a row:

| Enum | On which column | Values |
|---|---|---|
| `ExpenseKind` | `RecurringExpenses.Kind` | `Subscription`, `Utility`, `Insurance`, `Tax`, `Fee`, `Loan`, `Other` |
| `ExpenseStatus` | `RecurringExpenses.Status` | `Active`, `Paused`, `Cancelled` |
| `IntervalUnit` | `RecurringExpenses.IntervalUnit` | `Day`, `Week`, `Month`, `Year` |
| `AmountMode` | `RecurringExpenses.AmountMode` | `Fixed`, `Variable`, `Approximate` |
| `NoticeUnit` | `RecurringExpenses.NoticeUnit` | `Day`, `Week`, `Month` |
| `ChargeSource` | `ChargeRecords.Source` | `Manual`, `BankImport`, `WallosImport`, `Demo` |

---

<p align="center"><sub>Last updated: 2026-12-16</sub></p>

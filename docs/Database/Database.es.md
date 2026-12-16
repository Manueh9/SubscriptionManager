# 🗄️ Estructura de la Base de Datos

[🇬🇧 English](./Database.en.md) | 🇪🇸 **Español**

> Esquema de la base de datos local SQLite, generado a partir del modelo de dominio de EF Core (ver [Alcance del Proyecto](../ProjectScope/ProjectScope.es.md)).

---

## 📋 Índice

1. [Visión general](#-visión-general)
2. [Diagrama entidad-relación](#-diagrama-entidad-relación)
3. [Tablas](#-tablas)
4. [Relaciones](#-relaciones)
5. [Referencia de enums](#-referencia-de-enums)

---

## 🔎 Visión general

La base de datos es un único fichero local **SQLite** (`data.db`), gestionado íntegramente mediante **migraciones de EF Core** — el esquema nunca se edita a mano, se genera a partir de las entidades C# de `Domain/Entities/` y las configuraciones Fluent API de `Infrastructure/Persistence/Configurations/`.

Actualmente existen cinco tablas: `RecurringExpenses`, `ChargeRecords`, `ImportProfiles`, `AppSettings` y `PriceHistories` — el modelo de la Fase 1 de la especificación, que sustituyó a `Categories`/`Subscriptions` (apartado 4.8).

**Ubicación y copias de seguridad**: por defecto, el fichero vive en la carpeta de datos de aplicación del usuario (`%AppData%/SubscriptionManager/data.db` en Windows; `~/Library/Application Support/SubscriptionManager/data.db` en macOS) — configurable con `ConnectionStrings:DefaultConnection` en `appsettings.json` si se necesita otra ruta. Al arrancar, si hay migraciones pendientes y el fichero ya existe, se copia primero a una carpeta `backups/` junto a él (con marca de tiempo en el nombre), conservando solo las 10 copias más recientes, y después se aplican las migraciones (`DatabaseMigrationService`).

---

## 🧩 Diagrama entidad-relación

```mermaid
erDiagram
    RECURRING_EXPENSE ||--o{ CHARGE_RECORD : "tiene"
    RECURRING_EXPENSE ||--o{ PRICE_HISTORY : "registra cambios de"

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

`ImportProfile` y `AppSettings` no tienen ninguna relación con el resto — son independientes.

---

## 📑 Tablas

### `RecurringExpenses`

| Columna | Tipo | Restricciones | Descripción |
|---|---|---|---|
| `Id` | `INTEGER` | PK, autoincremental | Identificador único. |
| `Name` | `TEXT` | Obligatorio, máx. 100 caracteres | Nombre del gasto. **Sin** restricción de unicidad (decidido con Manuel, apartado 4.3). |
| `Description` | `TEXT` | Opcional, máx. 500 caracteres | Notas libres. |
| `Kind` | `TEXT` (enum) | Obligatorio | Tipo de gasto. Ver [referencia de enums](#-referencia-de-enums). |
| `Status` | `TEXT` (enum) | Obligatorio | Estado actual. |
| `IntervalCount` | `INTEGER` | Obligatorio, 1–365 | Junto con `IntervalUnit`, cada cuánto se repite. |
| `IntervalUnit` | `TEXT` (enum) | Obligatorio | Unidad del intervalo. |
| `AnchorDate` | `TEXT` (DateOnly) | Opcional | Una fecha en la que hay/habrá un cobro. `null` ⇒ gasto incompleto. |
| `ActiveMonths` | `INTEGER` | Opcional | Máscara de bits de 12 (bit 0 = enero). Solo con `IntervalUnit` ≠ `Year`. |
| `StartDate` / `EndDate` | `TEXT` (DateOnly) | Opcionales | Límites de vigencia del gasto. |
| `AmountMode` | `TEXT` (enum) | Obligatorio | `Fixed`/`Variable`/`Approximate`. |
| `Amount` | `TEXT` (decimal, precisión 10,2) | Opcional | Importe fijo/estimación inicial. `null` con `Fixed`/`Variable` ⇒ incompleto. |
| `AmountMin` / `AmountMax` | `TEXT` (decimal, precisión 10,2) | Opcionales | Rango, solo `Approximate`. |
| `CommitmentEndDate` | `TEXT` (DateOnly) | Opcional | Fin de permanencia. |
| `EarlyCancellationFee` | `TEXT` (decimal, precisión 10,2) | Opcional | Penalización por cancelar antes. |
| `PromoEndDate` / `PriceAfterPromo` | `TEXT` (DateOnly) / `TEXT` (decimal) | Opcionales | Fin de precio promocional y precio tras ella. |
| `TrialEndDate` | `TEXT` (DateOnly) | Opcional | Fin de prueba gratuita. |
| `NoticeAmount` / `NoticeUnit` | `INTEGER` / `TEXT` (enum) | Opcionales, los dos o ninguno | Preaviso para darse de baja. |
| `RemindBeforeCharge` / `RemindBeforeDeadline` | `INTEGER` (bool) | Obligatorios | Avisos en el calendario ICS (Fase 5). |
| `AccentColor` | `TEXT` | Obligatorio, 7 caracteres | `#RRGGBB`. |
| `Icon` | `TEXT` | Obligatorio, máx. 20 caracteres | Una de las 24 claves válidas (apartado 4.9). |
| `CatalogId` | `TEXT` | Opcional, máx. 50 caracteres | Id del catálogo (Fase 3), si vino de ahí. |
| `IsDemo` | `INTEGER` (bool) | Obligatorio | `true` en datos de ejemplo (Fase 7). |
| `CreatedAt` / `UpdatedAt` | `TEXT` (DateTime) | Obligatorios | Marcas de tiempo UTC. |

`IsIncomplete`/`MissingFields` **no son columnas** — son propiedades calculadas de la entidad (`RecurringExpense.cs`), ignoradas explícitamente del modelo (`builder.Ignore(...)`).

### `ChargeRecords`

| Columna | Tipo | Restricciones | Descripción |
|---|---|---|---|
| `Id` | `INTEGER` | PK, autoincremental | Identificador único. |
| `RecurringExpenseId` | `INTEGER` | FK → `RecurringExpenses.Id`, `CASCADE` al borrar | Gasto al que pertenece el cobro. |
| `Date` | `TEXT` (DateOnly) | Obligatorio | Fecha del cobro. |
| `Amount` | `TEXT` (decimal, precisión 10,2) | Obligatorio, > 0 | Importe real cobrado. |
| `Source` | `TEXT` (enum) | Obligatorio | `Manual`/`BankImport`/`WallosImport`/`Demo`. |
| `BankConcept` | `TEXT` | Opcional, máx. 200 caracteres | Concepto original del extracto, si vino de importación. |
| `DedupKey` | `TEXT` | Opcional, máx. 64 caracteres | Solo importaciones. Único junto a `RecurringExpenseId`. |
| `IsDemo` | `INTEGER` (bool) | Obligatorio | |
| `CreatedAt` | `TEXT` (DateTime) | Obligatorio | |

### `PriceHistories`

| Columna | Tipo | Restricciones | Descripción |
|---|---|---|---|
| `Id` | `INTEGER` | PK, autoincremental | Identificador único. |
| `RecurringExpenseId` | `INTEGER` | FK → `RecurringExpenses.Id`, `CASCADE` al borrar | Gasto al que pertenece este cambio de importe. |
| `OldPrice` / `NewPrice` | `TEXT` (decimal, precisión 10,2) | Obligatorios | Importe antes/después del cambio. |
| `ChangedAt` | `TEXT` (DateTime) | Obligatorio | Fecha del cambio (UTC). |

### `ImportProfiles`

| Columna | Tipo | Restricciones | Descripción |
|---|---|---|---|
| `Id` | `INTEGER` | PK, autoincremental | Identificador único. |
| `HeaderSignature` | `TEXT` | Obligatorio, máx. 64, **único** | Hash SHA-256 de la cabecera normalizada del extracto. |
| `DateColumn` / `ConceptColumn` | `INTEGER` | Obligatorios | Índice de columna (0-based). |
| `AmountColumn` / `DebitColumn` / `CreditColumn` / `SignColumn` | `INTEGER` | Opcionales | O `AmountColumn`, o el par `DebitColumn`+`CreditColumn`, nunca ambos ni ninguno. |
| `DateFormat` | `TEXT` | Opcional | Uno de los 6 formatos que el importador reconoce. |
| `DecimalSeparator` | `TEXT` (char) | Opcional | `.` o `,`. |
| `CreatedAt` / `LastUsedAt` | `TEXT` (DateTime) | Obligatorios | `LastUsedAt` se actualiza cada vez que se reutiliza el perfil. |

### `AppSettings`

**Fila única** (`Id = 1`, por convención de la aplicación, no de la base de datos) — ajustes globales.

| Columna | Tipo | Restricciones | Descripción |
|---|---|---|---|
| `Id` | `INTEGER` | PK, autoincremental | Siempre `1`. |
| `PaydayDay` | `INTEGER` | Opcional, 1–31 | Día de cobro de la nómina. `null` desactiva lo relacionado con ella. |
| `PaymentsPerYear` | `INTEGER` | Obligatorio, 12 o 14 | |
| `ExtraPayMonths` | `INTEGER` | Obligatorio | Máscara de bits, solo relevante con 14 pagas. |
| `ReminderDaysBefore` | `INTEGER` | Obligatorio, 1–30 | Antelación de los avisos del ICS. |
| `ReminderHour` | `INTEGER` | Obligatorio, 0–23 | Hora local del aviso. |
| `IsDemo` | `INTEGER` (bool) | Obligatorio | |

No se guarda el importe de la nómina — no hace falta, y es un dato sensible (apartado 4.7).

> SQLite no tiene un tipo `DECIMAL` nativo: el proveedor Sqlite de EF Core guarda los valores `decimal` como `TEXT` para preservar la precisión exacta (sin redondeos de coma flotante). Las fechas de calendario (`DateOnly`) se guardan como `TEXT` en formato `yyyy-MM-dd`; las marcas de tiempo (`DateTime`) como `TEXT` en ISO 8601 completo, siempre en UTC.

---

## 🔗 Relaciones

| Relación | Cardinalidad | Al borrar (`On Delete`) | Por qué |
|---|---|---|---|
| `RecurringExpense` → `ChargeRecord` | 1 gasto → muchos cobros | `CASCADE` | Un cobro no tiene sentido sin el gasto al que pertenece. |
| `RecurringExpense` → `PriceHistory` | 1 gasto → muchos registros de historial | `CASCADE` | Mismo motivo — un registro histórico no significa nada sin su gasto. |

`ImportProfile` y `AppSettings` no participan en ninguna relación.

---

## 🔢 Referencia de enums

A diferencia del modelo anterior, estos seis enums se guardan como **texto**, no como número (apartado 4.2 de la especificación — configurado en `SubscriptionManagerDbContext.ConfigureConventions`). Los valores posibles, tal cual aparecen en una fila:

| Enum | En qué columna | Valores |
|---|---|---|
| `ExpenseKind` | `RecurringExpenses.Kind` | `Subscription`, `Utility`, `Insurance`, `Tax`, `Fee`, `Loan`, `Other` |
| `ExpenseStatus` | `RecurringExpenses.Status` | `Active`, `Paused`, `Cancelled` |
| `IntervalUnit` | `RecurringExpenses.IntervalUnit` | `Day`, `Week`, `Month`, `Year` |
| `AmountMode` | `RecurringExpenses.AmountMode` | `Fixed`, `Variable`, `Approximate` |
| `NoticeUnit` | `RecurringExpenses.NoticeUnit` | `Day`, `Week`, `Month` |
| `ChargeSource` | `ChargeRecords.Source` | `Manual`, `BankImport`, `WallosImport`, `Demo` |

---

<p align="center"><sub>Última actualización: 2026-12-16</sub></p>

# 🔬 Guía de Código — `DTO/`

[← Índice](./CodeGuide.es.md)

Cuarenta ficheros hoy, todos `record` (ver [Concepts.md § DTOs](../Concepts/Concepts.es.md#-dtos-contra-entidades-dos-formas-de-los-mismos-datos) para qué es un DTO y por qué `record`). Mismo patrón de siempre: `*Request` para lo que entra, `*Response` para lo que sale, validación de forma (`[EnumDataType]`) solo donde el framework puede comprobarla sola — las reglas de negocio de verdad siguen viviendo en el dominio. Este documento solo cubre, en detalle, los DTOs de gastos/cobros/historial/ajustes/resumen/previsión de las Fases 1-2 — los ~19 añadidos en fases posteriores para el importador de extractos y Wallos (`ImportColumnMappingRequest/Response`, `CommitImportRequest/Response`, `WallosPreviewResponse`, `WallosCommitRequest/Response`...) se documentan junto a su propio endpoint, en [Import.es.md](./Import.es.md), [Imports.es.md](./Imports.es.md), [Wallos.es.md](./Wallos.es.md) y [Controllers.es.md](./Controllers.es.md).

---

## `RecurringExpenseCreateRequest.cs`

Espejo del constructor de `RecurringExpense` (ver [Domain.es.md](./Domain.es.md)) — mismos 23 campos, mismo orden. No incluye `isDemo`: no es algo que se deba poder fijar por la API normal, solo lo usará el modo demo (Fase 7) por su cuenta.

```csharp
[EnumDataType(typeof(ExpenseKind), ErrorMessage = "El tipo de gasto indicado no es válido.")] ExpenseKind Kind
```
Mismo patrón ya visto con `BillingCycle`/`SubscriptionStatus`: si llega un número que no corresponde a ningún valor de `ExpenseKind`, la petición se rechaza con `400` **antes** de que la acción del controller llegue a ejecutarse. Aquí hay cuatro enums distintos con esta misma protección (`Kind`, `IntervalUnit`, `AmountMode`, `NoticeUnit`) — uno por cada campo de la entidad que es un enum "de entrada".

### `Name`/`Kind`/`IntervalCount`/`IntervalUnit`/`AmountMode`: anulables desde la Fase 3, mini-fase C

Hasta la mini-fase C, `Kind` no tenía valor por defecto en absoluto (obligatorio en el JSON) e `IntervalCount`/`IntervalUnit`/`AmountMode` tenían uno fijo (`1`/`Month`/`Fixed`) — si la petición no los mandaba, el DTO ya les ponía ese valor **antes** de que el controller pudiera hacer nada, así que no había manera de distinguir "no venía" de "venía explícitamente con el mismo valor que el por defecto". `catalogId` (apartado 10.4) necesita justo esa distinción: si el catálogo dice que `ibi` es `Tax`/`Year`, y la petición no manda `kind` en absoluto, tiene que ganar el catálogo — pero si la petición sí manda `kind: "Subscription"` a propósito (aunque sea "el mismo valor que ya tenía el DTO por defecto" en los casos de `IntervalCount`/`IntervalUnit`/`AmountMode`), tiene que ganar la petición.

La solución: estos cinco campos pasan a ser anulables (`string? Name`, `ExpenseKind? Kind`, `int? IntervalCount`, `IntervalUnit? IntervalUnit`, `AmountMode? AmountMode`, todos `= null` por defecto), y es el controller (`RecurringExpensesController.NewExpenseFrom`, ver [Controllers.es.md](./Controllers.es.md)) quien resuelve la cadena `petición ?? catálogo ?? el mismo valor literal de siempre` — así que, sin `catalogId`, el comportamiento es exactamente el que ya había. Efecto secundario, y una mejora real: antes, omitir `name` por completo disparaba la validación automática de `[ApiController]` para tipos de referencia no anulables, devolviendo el mensaje en **inglés** "The Name field is required" — con `Name` ya anulable, ese caso cae ahora en la validación del propio dominio (`RecurringExpense.EnsureIsValid`, que ya rechazaba un nombre en blanco), con su mensaje en español de siempre ("El nombre no puede estar vacío"). Las dos situaciones (nombre ausente del todo, nombre con solo espacios) dan ahora la misma forma de error, donde antes daban dos distintas.

## `RecurringExpenseUpdateRequest.cs`

Comparado con el de creación, le faltan tres cosas **a propósito**: `AmountMode`, `AmountMin` y `AmountMax`. `RecurringExpense` no tiene, hoy, ningún método para cambiar esos tres campos después de creado (solo `ChangeAmount`, y solo para `Amount` en modo `Fixed`) — así que el DTO no ofrece una vía para pedir algo que el dominio no sabe hacer. Si se intentara, el campo simplemente no existiría en el JSON de entrada; no haría falta ni rechazarlo, `[ApiController]` lo ignoraría sin más si viniera de todas formas.

`Amount` **sí** está — es el único campo de la familia de importe que se puede tocar por aquí, y es justo el que el controller usa para decidir si hay que llamar a `RecurringExpense.ChangeAmount` (ver [Controllers.es.md](./Controllers.es.md)).

## `RecurringExpenseResponse.cs`

```csharp
public sealed record RecurringExpenseResponse
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    // ... los ~30 campos crudos ...
    public required bool IsIncomplete { get; init; }
    public required IReadOnlyList<string> MissingFields { get; init; }

    // Campos calculados (apartado 7.1)
    public required DateOnly? NextChargeDate { get; init; }
    // ... CycleProgress, NextChargeAmount, ChargesPerYear, AnnualCost, MonthlyEquivalent,
    // CancellationDeadline, PriceChange, TotalPaid, InTrial, UpcomingEvents ...
}
```
Desde la Fase 2 mini-fase E, este `record` cambió de sintaxis **posicional** (`RecurringExpenseResponse(int Id, string Name, ...)`) a propiedades con `{ get; init; }` marcadas `required`. El motivo es puramente de escala: entre los ~30 campos crudos y los ~17 calculados del apartado 7.1, un constructor posicional de 45 parámetros sería prácticamente imposible de leer o de modificar con seguridad (cualquier `decimal`/`bool`/`DateOnly?` mal colocado compilaría igual, en el hueco equivocado). Con propiedades, cada asignación lleva su propio nombre (`NextChargeDate = ...`, no "el campo número 34") y el compilador obliga a rellenar **todas** las marcadas `required` — ningún campo puede quedar olvidado sin que el código deje de compilar. Nada fuera de `RecurringExpensesController` construye este tipo directamente, así que este cambio de forma no afectó a ningún otro fichero (los tests solo leen sus propiedades, lo que funciona igual en los dos estilos).

Los campos crudos y `IsIncomplete`/`MissingFields` no cambiaron de significado — siguen siendo exactamente lo que ya había antes de la Fase 2. Los campos calculados son nuevos: `NextChargeDate`...`CycleProgress` (el "anillo", `ChargeCycleCalculator`) son los únicos **anulables** de este segundo grupo — van los cinco a la vez, o ninguno; el resto nunca es `null` (`CancellationDeadline`/`PriceChange` sí lo son, pero cada uno por su cuenta, no como grupo). Ver [Calculation.es.md](./Calculation.es.md) para cómo se calcula cada uno, y [Controllers.es.md](./Controllers.es.md) para dónde se redondean antes de llegar aquí.

## `RecurringExpenseDetailResponse.cs`

Los mismos campos que `RecurringExpenseResponse` (crudos y calculados), repetidos (no hereda de él, ni lo envuelve) — la especificación (apartado 7.1) muestra el detalle como un objeto **plano**, con `charges`/`priceHistory`/`priceHistorySeries` como campos más al mismo nivel, no anidados dentro de un sub-objeto "expense". Repetir la lista de campos en vez de reutilizarla por composición es la forma más simple de conseguir exactamente esa forma plana en el JSON — misma decisión de siempre, ahora también con propiedades `required`/`init` en vez de forma posicional, por el mismo motivo de escala que `RecurringExpenseResponse`.

`PriceHistorySeries` (apartado 5.6) ya está aquí desde la mini-fase E — viene directamente de `ExpensePriceInfoCalculator.Calculate(...).PriceHistorySeries`, reutilizando el propio `record PricePoint` de `Calculation/` en vez de un DTO aparte: no tiene ninguna propiedad de navegación ni preocupación propia de EF Core que esconder, así que no hacía falta un `*Response` nuevo solo para repetir sus dos campos (`Date`, `Amount`). `CancellationDeadline`, `PriceChange` y `UpcomingEvent` (dentro de `UpcomingEvents`) siguen la misma idea: son tipos de `Calculation/`, reutilizados tal cual como forma de la respuesta JSON.

## `ChargeRecordResponse.cs` / `PriceHistoryResponse.cs`

Espejos de `ChargeRecord`/`PriceHistory` (ver [Domain.es.md](./Domain.es.md)), sin su propiedad de navegación (`RecurringExpense`) — por el mismo motivo de siempre: serializar la entidad completa dentro de su propio registro de historial no tendría sentido, y podría dar lugar a una referencia circular. `ChargeRecordResponse` tampoco incluye `DedupKey` — es un dato interno de la deduplicación de importaciones (Fase 4), sin ningún uso para quien consume la API.

## `ChangeExpenseStatusRequest.cs`

```csharp
public record ChangeExpenseStatusRequest(
    [EnumDataType(typeof(ExpenseStatus), ErrorMessage = "El estado indicado no es válido.")] ExpenseStatus Status);
```
El cuerpo de `POST /api/expenses/{id}/status` — un único campo, igual que el `ChangeStatusRequest` que tenía el controller viejo para `Subscription`.

## `RegisterChargeRequest.cs`

```csharp
public record RegisterChargeRequest(DateOnly Date, decimal Amount);
```
El cuerpo de `POST /api/expenses/{id}/charges` — `Date` es `DateOnly`, no `DateTime`: un cobro ocurre un día concreto, sin hora, igual que las demás fechas de calendario de `RecurringExpense` (apartado 4.1). No valida que `Amount` sea positivo aquí — esa regla vive en `ChargeRecord.EnsureIsValid`, como con cualquier otra validación de negocio del proyecto.

## `AppSettingsResponse.cs` / `AppSettingsUpdateRequest.cs`

```csharp
public record AppSettingsResponse(
    int? PaydayDay, int PaymentsPerYear, int ExtraPayMonths, int ReminderDaysBefore, int ReminderHour, bool IsDemo);

public record AppSettingsUpdateRequest(
    int? PaydayDay, int PaymentsPerYear, int ExtraPayMonths, int ReminderDaysBefore, int ReminderHour);
```
Espejo de `AppSettings` (ver [Domain.es.md](./Domain.es.md)), sin ningún `Id` — a diferencia de todas las demás entidades del proyecto, solo existe una fila, así que exponer su id no aportaría nada a quien consuma la API. `AppSettingsUpdateRequest` le falta `IsDemo` a propósito, por el mismo motivo que a `AppSettings.UpdateSettings` le falta ese parámetro: activar o desactivar el modo demo no es un ajuste cualquiera, es una decisión de la Fase 7. Solo seis campos entre los dos, así que (a diferencia de `RecurringExpenseResponse`/`RecurringExpenseDetailResponse`) no hacía falta cambiar de forma posicional a `required`/`init` — con tan pocos campos, la forma posicional sigue siendo perfectamente legible.

## `SummaryResponse.cs` / `Next30DaysResponse.cs` / `KindSummaryResponse.cs` / `KindExpenseResponse.cs`

```csharp
public record SummaryResponse(
    decimal AnnualTotal, decimal MonthlyTotal,
    int ActiveCount, int IncompleteCount, int TrialCount, int InactiveCount,
    Next30DaysResponse Next30Days, decimal MonthlyToSetAside,
    IReadOnlyList<KindSummaryResponse> ByKind, IReadOnlyList<UpcomingEvent> UpcomingEvents);
```
La forma de `GET /api/summary` (apartado 5.7), en cuatro ficheros en vez de uno solo — cada uno con un único `record`, como el resto de `DTO/` — porque `Next30Days`/`ByKind` son objetos anidados de verdad en el JSON de salida (a diferencia del resto de la API, deliberadamente plana): el ejemplo de la especificación muestra `next30Days: { total, count, until }` y `byKind: [{ kind, annual, monthly, expenses: [...] }]` como sub-objetos, no como campos sueltos al mismo nivel.

`UpcomingEvents` reutiliza directamente `Calculation.UpcomingEvent` (igual que ya hace `RecurringExpenseResponse`, ver más arriba) — mismo motivo: ya es una forma de datos pura, sin nada de EF Core que esconder. `KindSummaryResponse`/`KindExpenseResponse`, en cambio, **no** reutilizan los `record` equivalentes de `Calculation/` (`KindSummary`/`KindExpenseSummary`) tal cual, porque esos llevan los importes **sin redondear** (la convención de siempre: `Calculation/` nunca redondea) — así que hacen falta sus propios DTOs, con los mismos campos, para que el controller pueda construir una copia con los importes ya redondeados a 2 decimales antes de servirlos.

## `ForecastResponse.cs` / `ForecastChargeResponse.cs` / `ForecastMonthResponse.cs` / `PaydayResponse.cs` / `BeforeNextPaydayResponse.cs` / `BetweenPaydaysResponse.cs` / `HuchaResponse.cs` / `HuchaItemResponse.cs`

```csharp
public record ForecastResponse(
    IReadOnlyList<ForecastChargeResponse> Charges, IReadOnlyList<ForecastMonthResponse> Months,
    IReadOnlyList<PaydayResponse>? Paydays, BeforeNextPaydayResponse? BeforeNextPayday, BetweenPaydaysResponse? BetweenPaydays,
    HuchaResponse Hucha);
```
La forma de `GET /api/forecast` (apartados 5.8 y 5.9) — ocho ficheros, uno por `record`, por el mismo motivo que los DTOs del resumen: cada sub-objeto del JSON (`months[]`, `beforeNextPayday`, `betweenPaydays`, `hucha`, `hucha.items[]`) es su propio tipo. `Paydays`/`BeforeNextPayday`/`BetweenPaydays` son los tres anulables **a la vez** — van `null` juntos cuando `AppSettings.PaydayDay` es `null` (apartado 5.8: "Nómina (solo si `PaydayDay` no es null)").

Ninguno de los ocho reutiliza su equivalente de `Calculation/` (`ForecastCharge`, `ForecastMonth`, `Payday`, `BeforeNextPayday`, `BetweenPaydays`, `Hucha`, `HuchaItem`) — todos llevan algún importe sin redondear, así que todos necesitan su copia en `DTO/` con el mismo nombre, para que el controller pueda construirla con los importes ya redondeados. `PaydayResponse` es la única excepción que **sí** podría haber reutilizado su `record` de `Calculation/` tal cual (no lleva ningún importe) — no lo hace, simplemente por coherencia con el resto del grupo: todo lo que entra en `ForecastResponse` pasa por su propio DTO.

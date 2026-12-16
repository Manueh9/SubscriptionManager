# 🔬 Guía de Código — `DTO/`

[← Índice](./CodeGuide.es.md)

Siete ficheros, todos `record` (ver [Concepts.md § DTOs](../Concepts/Concepts.es.md#-dtos-contra-entidades-dos-formas-de-los-mismos-datos) para qué es un DTO y por qué `record`). Mismo patrón de siempre: `*Request` para lo que entra, `*Response` para lo que sale, validación de forma (`[EnumDataType]`) solo donde el framework puede comprobarla sola — las reglas de negocio de verdad siguen viviendo en el dominio.

---

## `RecurringExpenseCreateRequest.cs`

Espejo del constructor de `RecurringExpense` (ver [Domain.es.md](./Domain.es.md)) — mismos 23 campos, mismo orden, mismos valores por defecto. No incluye `isDemo`: no es algo que se deba poder fijar por la API normal, solo lo usará el modo demo (Fase 7) por su cuenta.

```csharp
[EnumDataType(typeof(ExpenseKind), ErrorMessage = "El tipo de gasto indicado no es válido.")] ExpenseKind Kind
```
Mismo patrón ya visto con `BillingCycle`/`SubscriptionStatus`: si llega un número que no corresponde a ningún valor de `ExpenseKind`, la petición se rechaza con `400` **antes** de que la acción del controller llegue a ejecutarse. Aquí hay cuatro enums distintos con esta misma protección (`Kind`, `IntervalUnit`, `AmountMode`, `NoticeUnit`) — uno por cada campo de la entidad que es un enum "de entrada".

## `RecurringExpenseUpdateRequest.cs`

Comparado con el de creación, le faltan tres cosas **a propósito**: `AmountMode`, `AmountMin` y `AmountMax`. `RecurringExpense` no tiene, hoy, ningún método para cambiar esos tres campos después de creado (solo `ChangeAmount`, y solo para `Amount` en modo `Fixed`) — así que el DTO no ofrece una vía para pedir algo que el dominio no sabe hacer. Si se intentara, el campo simplemente no existiría en el JSON de entrada; no haría falta ni rechazarlo, `[ApiController]` lo ignoraría sin más si viniera de todas formas.

`Amount` **sí** está — es el único campo de la familia de importe que se puede tocar por aquí, y es justo el que el controller usa para decidir si hay que llamar a `RecurringExpense.ChangeAmount` (ver [Controllers.es.md](./Controllers.es.md)).

## `RecurringExpenseResponse.cs`

```csharp
public record RecurringExpenseResponse(
    int Id, string Name, /* ... */, bool IsIncomplete, IReadOnlyList<string> MissingFields);
```
Todos los campos crudos de la entidad, en el mismo orden — más `IsIncomplete`/`MissingFields`, que no son columnas de la base de datos (son propiedades calculadas de la propia entidad, ver [Domain.es.md](./Domain.es.md)) pero sí tienen sentido en la respuesta, porque no dependen de ningún motor de cálculo: se derivan solo de los datos que el gasto ya tiene. Lo que **no** está aquí son los campos calculados de verdad del apartado 7.1 (`nextChargeDate`, `cycleProgress`...) — esos sí necesitan la Fase 2.

## `RecurringExpenseDetailResponse.cs`

Los mismos campos que `RecurringExpenseResponse`, repetidos (no hereda de él, ni lo envuelve) — la especificación (apartado 7.1) muestra el detalle como un objeto **plano**, con `charges`/`priceHistory` como dos campos más al mismo nivel, no anidados dentro de un sub-objeto "expense". Repetir la lista de campos en vez de reutilizarla por composición es la forma más simple de conseguir exactamente esa forma plana en el JSON.

`priceHistorySeries`, que sí aparece en el ejemplo de la especificación, se queda fuera por ahora — es una serie pensada para un gráfico (Fase 8), no hay nada todavía que la consuma.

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

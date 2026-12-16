# 🔬 Guía de Código — `Controllers/`

[← Índice](./CodeGuide.es.md)

Un único controller por ahora. Los campos calculados del apartado 7.1 de la especificación (`nextChargeDate`, `cycleProgress`, `cancellationDeadline`, `priceChange`, `totalPaid`, `upcomingEvents`...) no están aquí — necesitan el motor de cálculo de la Fase 2, que todavía no existe. Lo que sí hay son los campos crudos de `RecurringExpense`, más `charges`/`priceHistory` en el detalle.

---

## `RecurringExpensesController.cs`

```csharp
[ApiController]
[Route("api/expenses")]
public class RecurringExpensesController(SubscriptionManagerDbContext dbContext) : ControllerBase
```
`[Route("api/expenses")]` está fijada **a mano**, en vez de usar `[Route("api/[controller]")]` como hacían los controllers viejos — el token `[controller]` habría dado `api/RecurringExpenses`, y la especificación (apartado 7.1) pide `api/expenses`. Es la primera vez en el proyecto que el nombre de la clase y el de la ruta no coinciden.

### `Get(string status)` — `GET /api/expenses?status=active|paused|cancelled|all`
```csharp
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
```
`status` es un `string`, no un `ExpenseStatus` — a propósito: el enum no tiene ningún valor `"all"`, así que no se puede enlazar directamente con `[EnumDataType]` como en otros sitios. `Enum.TryParse<ExpenseStatus>(status, ignoreCase: true, out var parsedStatus)` intenta convertir el texto a un valor del enum **sin lanzar** si falla (de ahí `Try`); si `status` no es ni `"all"` ni un valor reconocido, `BadRequest(...)` → `400`. El orden por `Name` es solo para que la lista salga en un orden estable y predecible — la especificación pide ordenar por `nextChargeDate`, que no existe todavía (Fase 2); esto es un sustituto provisional, no el definitivo.

### `GetById(int id)` — `GET /api/expenses/{id}`
```csharp
var charges = await dbContext.ChargeRecords
    .AsNoTracking()
    .Where(charge => charge.RecurringExpenseId == id)
    .OrderByDescending(charge => charge.Date)
    .Take(24)
    .Select(charge => new ChargeRecordResponse(...))
    .ToListAsync();

var priceHistory = await dbContext.PriceHistories
    .AsNoTracking()
    .Where(history => history.RecurringExpenseId == id)
    .OrderByDescending(history => history.ChangedAt)
    .Select(history => new PriceHistoryResponse(...))
    .ToListAsync();
```
Tres consultas separadas (la del propio gasto, antes de este fragmento, más estas dos) — una por cada pieza de datos que pide la especificación para el detalle (apartado 7.1: "más `charges` (los últimos 24), `priceHistory`"). `.Take(24)` después de `.OrderByDescending(charge => charge.Date)` es justo eso — los 24 cobros más recientes, ni uno más. El historial de precio, en cambio, no tiene límite — se devuelve completo.

### `Create(RecurringExpenseCreateRequest request)` — `POST /api/expenses`
Construye el `RecurringExpense` con **argumentos con nombre** (`name: request.Name, kind: request.Kind, ...`), no posicionales — con 23 parámetros, emparejar por posición a ciegas sería frágil (ver [Domain.es.md](./Domain.es.md)). Todo lo demás es el mismo patrón ya visto en los controllers viejos: `Add` + `SaveChangesAsync` + `CreatedAtAction`.

### `Update(int id, RecurringExpenseUpdateRequest request)` — `PUT /api/expenses/{id}`
```csharp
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

expense.UpdateDetails(/* todo lo demás, sin AmountMode/Amount/AmountMin/AmountMax */);
```
El único sitio donde la actualización se parte en dos llamadas al dominio, no una. `request.Amount != expense.Amount` detecta si de verdad hay un cambio (comparación de `decimal?`, que también cubre el caso de que los dos sean `null`) — si no hay cambio, ni siquiera se llama a `ChangeAmount`, evitando el rechazo que `PriceHistory` haría igualmente por "mismo precio que el actual". `ChangeAmount` puede devolver `null` (cuando se está completando un gasto incompleto, apartado 4.3) — por eso el `if (priceHistory is not null)` antes de añadirlo al `DbContext`; añadir un `null` a un `DbSet` ni siquiera compilaría, pero la comprobación deja explícito que es un caso real y esperado, no un descuido. Si `AmountMode` no es `Fixed`, esta rama no se ejecuta nunca — el importe de un gasto `Variable`/`Approximate` no se puede cambiar por este camino todavía (no existe el método del dominio para ello).

### `ChangeStatus(int id, ChangeExpenseStatusRequest request)` — `POST /api/expenses/{id}/status`
`POST`, no `PUT` — así lo pide la especificación (apartado 7.1), a diferencia del `PUT /api/Subscriptions/{id}/status` que tenía el controller viejo. Por lo demás, mismo patrón que `ChangePrice`/`ChangeStatus` de siempre: llama al método del dominio, que lanza si el estado no cambia (→ `400` vía `ArgumentExceptionHandler`).

### `RegisterCharge(int id, RegisterChargeRequest request)` — `POST /api/expenses/{id}/charges`
```csharp
var charge = new ChargeRecord(expense, request.Date, request.Amount, ChargeSource.Manual);
```
`ChargeSource.Manual` está **fijo en el código**, no viene del cuerpo de la petición — este endpoint es, por definición, el camino de los cobros registrados a mano (apartado 4.4); los que vengan importados de un extracto bancario (`ChargeSource.BankImport`) los creará el importador de la Fase 4, no este controller.

### `DeleteCharge(int id, int chargeId)` — `DELETE /api/expenses/{id}/charges/{chargeId}`
```csharp
var charge = await dbContext.ChargeRecords.FirstOrDefaultAsync(charge => charge.Id == chargeId && charge.RecurringExpenseId == id);
```
El filtro comprueba **las dos cosas a la vez** (`chargeId` **y** que pertenezca al gasto `id` de la ruta) — así, pedir borrar el cobro de un gasto usando el id de otro gasto distinto da `404`, no un borrado "que funciona por casualidad" ignorando la primera mitad de la URL.

### `Delete(int id)` — `DELETE /api/expenses/{id}`
Igual que los controllers viejos — pero aquí nunca hace falta preocuparse por restricciones de clave foránea: tanto `ChargeRecord` como `PriceHistory` están configurados con `OnDelete(DeleteBehavior.Cascade)` hacia `RecurringExpense` (ver [Persistence.es.md](./Persistence.es.md)), así que borrar el gasto se lleva automáticamente sus cobros y su historial.

### `ToResponse`, `ToDetailResponse`, `ToChargeResponse` (privados)
Tres métodos de mapeo, uno por forma de DTO — `ToDetailResponse` reutiliza exactamente los mismos campos que `ToResponse`, más `charges`/`priceHistory`, para no tener que mantener dos copias de la misma lista de 30 campos sincronizadas a mano si una cambia.

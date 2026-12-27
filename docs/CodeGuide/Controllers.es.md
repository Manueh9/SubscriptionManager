# 🔬 Guía de Código — `Controllers/`

[← Índice](./CodeGuide.es.md)

Seis controllers. Desde la mini-fase E (Fase 2), cada respuesta de `RecurringExpensesController` incluye los campos calculados del apartado 7.1 de la especificación (`nextChargeDate`, `cycleProgress`, `cancellationDeadline`, `priceChange`, `totalPaid`, `upcomingEvents`...), calculados en el momento contra "hoy" por el motor de `Calculation/` (ver [Calculation.es.md](./Calculation.es.md)) — nunca guardados en la base de datos. Desde la mini-fase F, `SettingsController` gestiona la fila única de `AppSettings` (apartado 4.7). Desde la mini-fase G, `SummaryController` expone el resumen del panel principal (apartado 5.7), y el redondeo de importes a 2 decimales (antes repetido dentro de `RecurringExpensesController`) se extrajo a `ApiRounding.cs`, compartido por los controllers que devuelven importes calculados. Desde la mini-fase H, `ForecastController` expone la previsión, la nómina y la hucha (apartados 5.8, 5.9) — con eso se cerró la Fase 2 entera. Desde la Fase 3 mini-fase B, `CatalogController` expone el catálogo de servicios (apartado 7.3). Desde la Fase 4 mini-fase G2, `ImportsController` sube ficheros a una sesión de importación y devuelve su análisis (apartado 7.4) — la lógica de verdad (lectura, detección, normalización) vive entera en `Import/`/`Imports/` (ver [Import.es.md](./Import.es.md) e [Imports.es.md](./Imports.es.md)); este controller solo orquesta.

---

## `RecurringExpensesController.cs`

```csharp
[ApiController]
[Route("api/expenses")]
public class RecurringExpensesController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider) : ControllerBase
{
    private DateOnly Today => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
```
`[Route("api/expenses")]` está fijada **a mano**, en vez de usar `[Route("api/[controller]")]` como hacían los controllers viejos — el token `[controller]` habría dado `api/RecurringExpenses`, y la especificación (apartado 7.1) pide `api/expenses`. Es la primera vez en el proyecto que el nombre de la clase y el de la ruta no coinciden.

`TimeProvider` es el segundo parámetro del constructor primario — este controller es, tal cual predecía el comentario de `Program.cs` desde la Fase 0 ("el motor de calendario de la Fase 2... es quien de verdad necesitará 'qué día es hoy'"), el primer sitio del dominio/la API que de verdad necesita saber qué día es hoy para calcular algo real. `Today` es una propiedad calculada (no un campo), para que cada petición lea la hora actual en el momento en que la pide, en vez de congelarla una sola vez al construir el controller — en los tests, `WebApiFactory` sustituye este `TimeProvider` por uno fijo (ver [Testing.es.md](../Testing/Testing.es.md)), así que todos los cálculos de una misma petición de test usan la misma fecha conocida de antemano.

### `Get(string status)` — `GET /api/expenses?status=active|paused|cancelled|all`
```csharp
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
    .Select(expense => ToResponse(expense, today, chargesByExpense[expense.Id].ToList(), priceHistoryByExpense[expense.Id].ToList()))
    .OrderBy(response => response.NextChargeDate is null)
    .ThenBy(response => response.NextChargeDate)
    .ToList();
```
`status` es un `string`, no un `ExpenseStatus` — a propósito: el enum no tiene ningún valor `"all"`, así que no se puede enlazar directamente con `[EnumDataType]` como en otros sitios. `Enum.TryParse<ExpenseStatus>(status, ignoreCase: true, out var parsedStatus)` intenta convertir el texto a un valor del enum **sin lanzar** si falla (de ahí `Try`); si `status` no es ni `"all"` ni un valor reconocido, `BadRequest(...)` → `400`.

El filtro por estado sigue yendo en la consulta a la base de datos (sin cambios), pero el **orden** ya no: `nextChargeDate` no es una columna, es un cálculo en memoria (`ChargeCycleCalculator`, Fase 2), así que no se le puede pedir a SQLite que ordene por él. La consulta trae los gastos sin ordenar, se calculan sus campos (incluido `NextChargeDate`), y **después** se ordena la lista ya mapeada: `OrderBy(response => response.NextChargeDate is null)` pone primero (`false` ordena antes que `true`) los que sí tienen uno, `ThenBy(response => response.NextChargeDate)` los ordena por fecha dentro de ese grupo — los que no tienen ninguno (`Paused`/`Cancelled`/incompletos) quedan todos al final, tal cual pide el apartado 7.1 ("con los incompletos al final").

Antes de poder calcular nada hace falta traer los cobros y el historial de precio de **todos** los gastos de la lista — sin esto, `ExpenseCostCalculator`/`ExpensePriceInfoCalculator`/`UpcomingEventCalculator` no tendrían datos para, por ejemplo, el importe `Variable` o `totalPaid`. En vez de una consulta por gasto (N+1), son dos consultas en total — una para todos los `ChargeRecord` cuyo `RecurringExpenseId` esté entre los ids de la página, otra igual para `PriceHistory` — agrupadas después con `ToLookup`, que da acceso O(1) a "los cobros de este gasto" por `Id` sin tener que filtrar la lista entera cada vez.

### `GetById(int id)` — `GET /api/expenses/{id}`
```csharp
var allCharges = await dbContext.ChargeRecords.AsNoTracking().Where(charge => charge.RecurringExpenseId == id).ToListAsync();
var priceHistory = await dbContext.PriceHistories.AsNoTracking().Where(history => history.RecurringExpenseId == id).ToListAsync();

var charges = allCharges
    .OrderByDescending(charge => charge.Date)
    .ThenByDescending(charge => charge.Id)
    .Take(24)
    .Select(ToChargeResponse)
    .ToList();
```
Antes de la Fase 2, esta consulta proyectaba directamente a `ChargeRecordResponse` dentro del propio `Select` de EF Core (SQL hacía el trabajo). Ahora no puede: los calculadores (`ExpenseCostCalculator`, `ExpensePriceInfoCalculator`...) necesitan los objetos `ChargeRecord`/`PriceHistory` **completos**, no su DTO — así que primero se traen las entidades enteras (`allCharges`/`priceHistory`, sin límite, para que `totalPaid`/`priceChange`/la media de cobros `Variable` tengan todos los datos reales), y **solo después**, en memoria, se recorta a los últimos 24 y se proyecta a `ChargeRecordResponse` para el campo `charges` de la respuesta (que es solo para mostrar, apartado 7.1: "los últimos 24"). El historial de precio no tiene ese límite — se devuelve completo en `priceHistory`, y también se usa entero para `priceHistorySeries`/`priceChange`.

### `Create`/`Preview` — `POST /api/expenses` / `POST /api/expenses/preview`
```csharp
private CatalogItem? CatalogItemFor(string? catalogId) => catalogId is null ? null : catalogService.FindById(catalogId);

private static RecurringExpense NewExpenseFrom(RecurringExpenseCreateRequest request, CatalogItem? catalogItem) => new(
    name: request.Name ?? catalogItem?.Name ?? "",
    kind: request.Kind ?? catalogItem?.Kind ?? ExpenseKind.Subscription,
    description: request.Description,
    intervalCount: request.IntervalCount ?? catalogItem?.IntervalCount ?? 1,
    intervalUnit: request.IntervalUnit ?? catalogItem?.IntervalUnit ?? IntervalUnit.Month,
    // ... anchorDate/startDate/endDate/amount/amountMin/amountMax/commitmentEndDate/
    // earlyCancellationFee/promoEndDate/priceAfterPromo/trialEndDate sin tocar: el
    // catálogo no tiene opinión sobre ninguno de ellos (apartado 10.1: "sin precios") ...
    amountMode: request.AmountMode ?? catalogItem?.AmountMode ?? AmountMode.Fixed,
    // ...
    noticeAmount: request.NoticeAmount ?? catalogItem?.Notice?.Amount,
    noticeUnit: request.NoticeUnit ?? catalogItem?.Notice?.Unit,
    // ...
    accentColor: request.AccentColor ?? catalogItem?.AccentColor,
    icon: request.Icon ?? catalogItem?.Icon,
    catalogId: request.CatalogId);
```
`Create` y `Preview` comparten exactamente la misma construcción del `RecurringExpense` (`NewExpenseFrom`, con **argumentos con nombre**, no posicionales — con 23 parámetros, emparejar por posición a ciegas sería frágil, ver [Domain.es.md](./Domain.es.md)) — la única diferencia entre los dos endpoints es que `Create` hace `Add` + `SaveChangesAsync` antes de responder, y `Preview` no hace ninguna de las dos cosas. `Preview` llama a `ToResponse(expense, Today, [], [])` con listas vacías de cobros/historial a propósito: un gasto que nunca se ha guardado no puede tener ninguno de los dos, así que `totalPaid` sale `0` y `priceChange` sale `null` en la vista previa, aunque el formulario ya tuviera cobros reales cargados en otra pantalla — ese dato no tiene sentido aquí todavía.

`Preview` no es `async` (no tiene ningún `await` dentro) — construir el `RecurringExpense` y calcular sus campos es puro, sin tocar la base de datos.

#### `catalogId` rellena huecos (apartado 10.4, Fase 3 mini-fase C)

`CatalogItemFor` busca el elemento del catálogo una sola vez por petición, antes de llamar a `NewExpenseFrom` — así `NewExpenseFrom` sigue siendo un método `static` puro (no necesita `catalogService`, solo el resultado ya resuelto). Si `request.CatalogId` es `null`, ni se llama a `CatalogService.FindById` — devuelve `null` directamente. Si `CatalogId` no es `null` pero no coincide con ningún elemento real, `FindById` ya devuelve `null` por su cuenta (ver [Catalog.es.md](./Catalog.es.md)): no hay ninguna rama especial aquí para "catalogId desconocido", simplemente `catalogItem` sale `null` y todos los `??` siguientes caen al último valor de la cadena, exactamente como si no hubiera `catalogId` en absoluto. Decisión deliberada: la especificación no dice que haya que rechazar un `catalogId` que no existe, así que no se rechaza — se guarda tal cual en `CatalogId` igualmente.

#### `IsDemo` (Fase 7, mini-fase C, apartado 11.4)

`NewExpenseFrom` ganó un parámetro `isDemo = false` con valor por defecto — `Create` calcula `var isDemo = await dbContext.IsDemoActiveAsync();` (ver [Persistence.es.md](./Persistence.es.md)) y se lo pasa; `Preview` nunca lo pasa, porque no guarda nada y el valor nunca llegaría a usarse. `RegisterCharge` hace la misma pregunta por su cuenta, para el `ChargeRecord` que registra a mano.

Cada campo sigue la misma cadena de tres eslabones, `request.Campo ?? catalogItem?.Campo ?? <valor por defecto de siempre>` — el último eslabón es, en cada caso, el literal que el DTO tenía como valor por defecto **antes** de esta mini-fase (`ExpenseKind.Subscription`, `1`, `IntervalUnit.Month`, `AmountMode.Fixed`, o simplemente `null` para los que ya eran anulables) — así que una petición sin `catalogId` se comporta exactamente igual que antes de que esto existiera. `AccentColor`/`Icon`, si ni la petición ni el catálogo los dan, se quedan en `null` — y es la propia `RecurringExpense` quien, con su `kind` ya resuelto, les pone el color/icono por defecto de ese tipo (ver [Domain.es.md](./Domain.es.md)); no hace falta repetir esa lógica aquí.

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
await dbContext.SaveChangesAsync();

return Ok(await BuildResponseAsync(expense));
```
El único sitio donde la actualización se parte en dos llamadas al dominio, no una. `request.Amount != expense.Amount` detecta si de verdad hay un cambio (comparación de `decimal?`, que también cubre el caso de que los dos sean `null`) — si no hay cambio, ni siquiera se llama a `ChangeAmount`, evitando el rechazo que `PriceHistory` haría igualmente por "mismo precio que el actual". `ChangeAmount` puede devolver `null` (cuando se está completando un gasto incompleto, apartado 4.3) — por eso el `if (priceHistory is not null)` antes de añadirlo al `DbContext`. Si `AmountMode` no es `Fixed`, esta rama no se ejecuta nunca — el importe de un gasto `Variable`/`Approximate` no se puede cambiar por este camino todavía.

`BuildResponseAsync` (privado, compartido con `ChangeStatus`) es distinto de `Preview`: aquí el gasto **sí** puede tener cobros/historial reales de antes, así que vuelve a consultarlos en la base de datos antes de calcular la respuesta — a diferencia de `Create`, donde un gasto recién nacido nunca tiene ninguno todavía (por eso `Create` pasa `[]`/`[]` directamente, sin otra consulta).

### `ChangeStatus(int id, ChangeExpenseStatusRequest request)` — `POST /api/expenses/{id}/status`
`POST`, no `PUT` — así lo pide la especificación (apartado 7.1), a diferencia del `PUT /api/Subscriptions/{id}/status` que tenía el controller viejo. Por lo demás, mismo patrón de siempre: llama al método del dominio, que lanza si el estado no cambia (→ `400` vía `ArgumentExceptionHandler`), y construye la respuesta con `BuildResponseAsync` (ver arriba).

### `RegisterCharge(int id, RegisterChargeRequest request)` — `POST /api/expenses/{id}/charges`
```csharp
var charge = new ChargeRecord(expense, request.Date, request.Amount, ChargeSource.Manual);
```
`ChargeSource.Manual` está **fijo en el código**, no viene del cuerpo de la petición — este endpoint es, por definición, el camino de los cobros registrados a mano (apartado 4.4); los que vengan importados de un extracto bancario (`ChargeSource.BankImport`) los creará el importador de la Fase 4, no este controller. Este endpoint devuelve el `ChargeRecordResponse` del cobro, no el gasto — no necesita ningún campo calculado.

### `DeleteCharge(int id, int chargeId)` — `DELETE /api/expenses/{id}/charges/{chargeId}`
```csharp
var charge = await dbContext.ChargeRecords.FirstOrDefaultAsync(charge => charge.Id == chargeId && charge.RecurringExpenseId == id);
```
El filtro comprueba **las dos cosas a la vez** (`chargeId` **y** que pertenezca al gasto `id` de la ruta) — así, pedir borrar el cobro de un gasto usando el id de otro gasto distinto da `404`, no un borrado "que funciona por casualidad" ignorando la primera mitad de la URL.

### `Delete(int id)` — `DELETE /api/expenses/{id}`
Igual que los controllers viejos — pero aquí nunca hace falta preocuparse por restricciones de clave foránea: tanto `ChargeRecord` como `PriceHistory` están configurados con `OnDelete(DeleteBehavior.Cascade)` hacia `RecurringExpense` (ver [Persistence.es.md](./Persistence.es.md)), así que borrar el gasto se lleva automáticamente sus cobros y su historial.

### `GetCalendar(int id)` — `GET /api/expenses/{id}/calendar.ics` (Fase 5, mini-fase D)
```csharp
[HttpGet("{id:int}/calendar.ics")]
public async Task<ActionResult> GetCalendar(int id)
{
    var expense = await dbContext.RecurringExpenses.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);
    if (expense is null) { return NotFound(); }

    var chargesByExpense = (await dbContext.ChargeRecords.AsNoTracking()
        .Where(charge => charge.RecurringExpenseId == id)
        .ToListAsync())
        .ToLookup(charge => charge.RecurringExpenseId);

    var settings = await dbContext.AppSettings.AsNoTracking().FirstOrDefaultAsync() ?? new AppSettings();
    var now = timeProvider.GetUtcNow();

    var ics = IcsCalendarBuilder.Build([expense], chargesByExpense, DateOnly.FromDateTime(now.UtcDateTime), settings.ReminderDaysBefore, settings.ReminderHour, now);

    return File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", "subscription-manager.ics");
}
```
Apartado 7.4: "solo los eventos de un gasto: fecha límite, fines de promoción, prueba y permanencia, y sus cobros de los próximos 12 meses" — literalmente `IcsCalendarBuilder.Build` (ver [Calendar.es.md](./Calendar.es.md)) con una lista de un único elemento, `[expense]`. Es la misma llamada que usa `CalendarController.Get` para "todos los gastos"; la única diferencia real entre los dos endpoints es cuántos elementos trae esa lista.

**`File(byte[], contentType, fileDownloadName)` deja que ASP.NET Core ponga las dos cabeceras que pide el apartado 11.3.** `ContentType` pasa tal cual a la cabecera `Content-Type` (con el `charset=utf-8` incluido en el propio string, no como un parámetro aparte), y `fileDownloadName` hace que ASP.NET Core añada automáticamente `Content-Disposition: attachment; filename="subscription-manager.ics"` — nadie construye esa cabecera a mano.

**Sin `AsNoTracking` en nada que se vaya a guardar** — todo este método es de solo lectura (`expense`, `chargesByExpense`, `settings`), igual que el resto de endpoints `GET` del controller.

### `CalculatedFields` y `Calculate` (privados)
```csharp
private readonly record struct CalculatedFields(
    ChargeCycle? Cycle, ExpenseCost Cost, CancellationDeadline? Deadline,
    ExpensePriceInfo PriceInfo, IReadOnlyList<UpcomingEvent> Events, bool InTrial);

private static CalculatedFields Calculate(RecurringExpense expense, DateOnly today, IReadOnlyList<ChargeRecord> charges, IReadOnlyList<PriceHistory> priceHistory) =>
    new(
        ChargeCycleCalculator.Calculate(expense, today),
        ExpenseCostCalculator.Calculate(expense, today, charges),
        CancellationDeadlineCalculator.Calculate(expense, today),
        ExpensePriceInfoCalculator.Calculate(expense, today, charges, priceHistory),
        UpcomingEventCalculator.Calculate(expense, today, charges),
        expense.TrialEndDate is { } trialEnd && trialEnd > today);
```
Las cinco llamadas al motor de cálculo (apartados 5.1 a 5.6), reunidas en un único sitio en vez de repetidas dentro de `ToResponse` y `ToDetailResponse` por separado — así una petición de detalle no calcula lo mismo dos veces solo porque su respuesta, además de los campos de la lista, también lleva `charges`/`priceHistory`/`priceHistorySeries`. `record struct` (no `record class`): es un valor pequeño, de corta vida, que solo existe mientras dura la llamada — no hay ninguna ventaja en reservarlo en el montón (heap) como haría una clase.

`InTrial` se calcula aquí mismo, con la misma comparación estricta (`>`, no `>=`) que ya usa `ExpenseCostCalculator` internamente para su propia exclusión (apartado 5.3) — no existe un método público en `Calculation/` para esto todavía porque es una única línea; no merece la pena un fichero propio solo por eso.

### `ToResponse`, `ToDetailResponse`, `ToChargeResponse`, `ToPriceHistoryResponse` (privados)
Cuatro métodos de mapeo. `ToResponse`/`ToDetailResponse` llaman a `Calculate(...)` una vez cada uno y rellenan el DTO correspondiente con un inicializador de objeto (`new RecurringExpenseResponse { Id = ..., Name = ..., ... }`) en vez de un constructor posicional — con ~45 campos entre los crudos y los calculados, emparejar por posición sería ilegible y una fuente real de errores ("qué `decimal`/`bool` va en qué hueco"); ver [Dtos.es.md](./Dtos.es.md) para por qué los propios DTOs cambiaron de forma posicional a propiedades `required`/`init`. Las dos listas de asignaciones (una por método) siguen duplicadas a propósito — es la misma decisión que ya existía entre `ToResponse`/`ToDetailResponse` antes de la Fase 2 (mantener la respuesta del detalle plana, no anidada dentro de la de la lista), simplemente con más campos ahora. Cada importe pasa por `ApiRounding.Round2(...)` (ver más abajo) antes de entrar en el DTO; `UpcomingEvents = fields.Events.Select(ApiRounding.Round).ToList()` hace lo mismo con los importes que lleva cada evento dentro.

---

## `ApiRounding.cs`

```csharp
internal static class ApiRounding
{
    public static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static UpcomingEvent Round(UpcomingEvent upcomingEvent) => upcomingEvent with
    {
        CurrentChargeAmount = Round2(upcomingEvent.CurrentChargeAmount),
        PriceAfterPromo = Round2(upcomingEvent.PriceAfterPromo),
        FirstChargeAfterTrialAmount = Round2(upcomingEvent.FirstChargeAfterTrialAmount),
        EarlyCancellationFee = Round2(upcomingEvent.EarlyCancellationFee),
    };
}
```
Extraído de `RecurringExpensesController` en la mini-fase G, en cuanto `SummaryController` necesitó exactamente el mismo redondeo — aquí, y solo aquí, se redondean los importes a 2 decimales con `MidpointRounding.AwayFromZero`. La regla general del proyecto ("calcula siempre sin redondear dentro de `Calculation/`, redondea solo al devolver importes por la API") se cumple exactamente en este punto, el último antes de que el valor salga hacia cualquier DTO.

`Round(UpcomingEvent)` es la parte nueva, y arregla un hueco real que se había quedado sin cubrir desde la mini-fase E: `UpcomingEvent` se reutiliza tal cual como forma de la respuesta (ver [Dtos.es.md](./Dtos.es.md)), pero lleva varios importes propios (`CurrentChargeAmount`, `PriceAfterPromo`, `FirstChargeAfterTrialAmount`, `EarlyCancellationFee`) que antes de este método se devolvían **sin redondear** — fácil de pasar por alto, porque el registro entero se asignaba de un bloque (`UpcomingEvents = fields.Events`) en vez de desempaquetar sus campos uno a uno como sí se hacía con `ExpenseCost`/`ExpensePriceInfo`. Por ejemplo, un gasto `Approximate` con `AmountMin`/`AmountMax` de céntimos impares podía dar un `CurrentChargeAmount` de tres decimales (`(10.01 + 10.02) / 2 = 10.015`) dentro de un evento `PromoEnd`. `with` (una expresión de `record` que crea una copia con algunos campos distintos, sin mutar el original) construye la versión redondeada sin tener que reescribir los siete campos que no cambian.

---

## `SettingsController.cs`

```csharp
[ApiController]
[Route("api/settings")]
public class SettingsController(SubscriptionManagerDbContext dbContext) : ControllerBase
```
El controller más pequeño del proyecto — solo dos acciones (`GET`/`PUT`), sin `TimeProvider`: nada de lo que gestiona `AppSettings` depende de "hoy".

### `GetOrCreateSettingsAsync` (privado)
```csharp
private async Task<AppSettings> GetOrCreateSettingsAsync()
{
    var settings = await dbContext.AppSettings.FirstOrDefaultAsync();

    if (settings is null)
    {
        settings = new AppSettings();
        dbContext.AppSettings.Add(settings);
        await dbContext.SaveChangesAsync();
    }

    return settings;
}
```
`AppSettings` se diseñó como una fila única sembrada por la migración de la Fase 1 (apartado 4.7) — en una base de datos real, siempre debería existir ya. Pero `WebApiFactory` (los tests) crea su base de datos con `Database.EnsureCreated()`, no con `Database.Migrate()` (ver [Testing.es.md](../Testing/Testing.es.md)) — y `EnsureCreated()` construye el esquema directamente a partir del modelo de EF Core, sin pasar por ninguna migración ni por el `INSERT` que esta sembraba a mano. Sin este método, `GET /api/settings` devolvería una fila inexistente (`null`) en cualquier base de datos que no hubiera pasado por esa migración en concreto. En vez de resolverlo solo en el entorno de test (por ejemplo, sembrando la fila a mano dentro de `WebApiFactory`), se resuelve aquí, en el propio controller: si no existe la fila, se crea con los valores por defecto del dominio (`new AppSettings()`) y se guarda — así el endpoint funciona igual sea cual sea el camino por el que llegó a existir la base de datos, sin que a quien llama le haga falta saber nada de esto.

`Get` y `Update` llaman a este mismo método — `Update` lo necesita además para asegurarse de que hay algo que actualizar antes de llamar a `UpdateSettings`.

### `Update(AppSettingsUpdateRequest request)` — `PUT /api/settings`
```csharp
settings.UpdateSettings(request.PaydayDay, request.PaymentsPerYear, request.ExtraPayMonths, request.ReminderDaysBefore, request.ReminderHour);
```
Solo cinco de los seis campos de `AppSettings` — `IsDemo` no es parámetro ni de `UpdateSettings` (ver [Domain.es.md](./Domain.es.md)) ni de `AppSettingsUpdateRequest` (ver [Dtos.es.md](./Dtos.es.md)): activar o desactivar el modo demo es una decisión de la Fase 7, no un ajuste cualquiera que se pueda cambiar por aquí sin más.

---

## `SummaryController.cs`

```csharp
[ApiController]
[Route("api/summary")]
public class SummaryController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SummaryResponse>> Get()
    {
        var expenses = await dbContext.RecurringExpenses.AsNoTracking().ToListAsync();
        var expenseIds = expenses.Select(expense => expense.Id).ToList();

        var chargesByExpense = (await dbContext.ChargeRecords.AsNoTracking()
            .Where(charge => expenseIds.Contains(charge.RecurringExpenseId))
            .ToListAsync())
            .ToLookup(charge => charge.RecurringExpenseId);

        var summary = ExpensesSummaryCalculator.Calculate(expenses, DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime), chargesByExpense);

        return Ok(ToResponse(summary));
    }
```
Un único endpoint, sin filtro — el resumen es siempre "sobre todos los gastos", así que no hay ningún `status` que aceptar como en `GET /api/expenses`. La consulta es la misma forma de dos pasos que ya usa `RecurringExpensesController.Get` (todos los gastos, más sus cobros agrupados con `ToLookup`) — aquí sin el segundo `ToLookup` de `PriceHistory`, porque `ExpensesSummaryCalculator` no lo necesita: ni `ExpenseCostCalculator` ni `UpcomingEventCalculator` (los dos únicos cálculos por gasto que usa el resumen) piden el historial de precio, a diferencia de `ExpensePriceInfoCalculator` (que sí lo usaría para `priceChange`, pero eso no forma parte del resumen).

### `ToResponse` (privados, dos sobrecargas)
```csharp
private static SummaryResponse ToResponse(ExpensesSummary summary) => new(
    ApiRounding.Round2(summary.AnnualTotal),
    // ...
    summary.ByKind.Select(ToResponse).ToList(),
    summary.UpcomingEvents.Select(ApiRounding.Round).ToList());

private static KindSummaryResponse ToResponse(KindSummary kind) => new(...);
```
Dos métodos `ToResponse`, sobrecargados por tipo de parámetro (`ExpensesSummary` y `KindSummary`) — el primero delega en el segundo para construir cada elemento de `ByKind`, en vez de aplanar todo en un único método gigante. Cada campo numérico pasa por `ApiRounding.Round2(...)` aquí, nunca dentro de `ExpensesSummaryCalculator` — la misma regla de siempre: `Calculation/` no redondea, el controller sí, justo antes de que el valor salga hacia el DTO.

---

## `ForecastController.cs`

```csharp
[ApiController]
[Route("api/forecast")]
public class ForecastController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ForecastResponse>> Get([FromQuery] int days = 90)
    {
        if (days is < 1 or > 365)
        {
            return BadRequest("El número de días debe estar entre 1 y 365.");
        }
        // ...
        var settings = await dbContext.AppSettings.AsNoTracking().FirstOrDefaultAsync() ?? new AppSettings();
        // ...
    }
}
```
El último controller de la Fase 2. `days` se valida aquí, no en `ForecastCalculator` (apartado 7.2: "entre 1 y 365, por defecto 90") — el mismo patrón que ya usa `Get` de `RecurringExpensesController` con el `status` no reconocido: la validación de forma vive en el controller, antes de llamar al motor de cálculo.

La lectura de `AppSettings` es deliberadamente distinta de la de `SettingsController.GetOrCreateSettingsAsync` (ver más arriba): aquí, si la fila no existe, se usa un `new AppSettings()` **en memoria**, nunca guardado — un `GET` no tiene por qué crear nada en la base de datos. `SettingsController` sí necesita que la fila exista de verdad, porque un `PUT` posterior necesita algo que actualizar; `ForecastController` solo necesita los valores por defecto para calcular, y esos ya los conoce el propio constructor de `AppSettings` sin que haga falta persistir nada.

### `ToResponse` (privado)
Construye el `ForecastResponse` campo a campo, igual que `SummaryController` — cada importe (`charges[].amount`, `months[].total`, `beforeNextPayday.total`, `betweenPaydays.total`, `hucha.monthlyAmount`, cada `hucha.items[].nextAmount`/`monthlyShare`/`shouldHaveSaved`) pasa por `ApiRounding.Round2(...)`. `Paydays`/`BeforeNextPayday`/`BetweenPaydays` se mapean con `?.`/el patrón `is { } valor ? ... : null`, para que sigan siendo `null` en la respuesta exactamente cuando lo son en el `Forecast` que devuelve el motor de cálculo (es decir, cuando `AppSettings.PaydayDay` es `null`).

---

## `CatalogController.cs`

```csharp
[ApiController]
[Route("api/catalog")]
public class CatalogController(CatalogService catalogService) : ControllerBase
{
    [HttpGet]
    public ActionResult<IEnumerable<CatalogItem>> Get([FromQuery] string? q) => Ok(catalogService.Search(q));

    [HttpGet("{id}")]
    public ActionResult<CatalogItem> GetById(string id)
    {
        var item = catalogService.FindById(id);

        return item is null ? NotFound() : Ok(item);
    }
}
```
El primer controller sin `DbContext` — el catálogo no vive en la base de datos, así que solo necesita `CatalogService` (ver [Catalog.es.md](./Catalog.es.md)), inyectado como cualquier otro servicio. Devuelve `CatalogItem`/`IEnumerable<CatalogItem>` directamente, sin ningún DTO propio: a diferencia de `RecurringExpenseResponse` y compañía, `CatalogItem` no tiene ningún importe que redondear ni ninguna propiedad de navegación de EF Core que esconder — ya es, de por sí, exactamente la forma que debe tener la respuesta JSON.

Toda la lógica de verdad (buscar, filtrar por nombre/alias, el límite de 10, encontrar por id) vive en `CatalogService.Search`/`FindById`, no aquí — el controller solo traduce la petición HTTP a esa llamada y el resultado a un código de estado (`NotFound()` si `GetById` no encuentra nada). Mismo reparto de responsabilidades que ya usan los demás controllers con sus propios motores de cálculo.

---

## `ImportsController.cs` (Fase 4, mini-fases G2 a G5, y H1 en curso)

```csharp
[ApiController]
[Route("api/imports")]
public class ImportsController(ImportSessionStore sessions, SubscriptionManagerDbContext dbContext, CatalogService catalogService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ImportSessionResponse>> Create(IFormFile file) { ... }

    [HttpPost("{id}/files")]
    public async Task<ActionResult<ImportSessionResponse>> AddFile(string id, IFormFile file) { ... }

    [HttpPut("{id}/files/{fileId}/mapping")]
    public async Task<ActionResult<ImportedFileResponse>> UpdateMapping(string id, string fileId, UpdateImportMappingRequest request) { ... }

    [HttpGet("{id}/detections")]
    public ActionResult<ImportDetectionsResponse> GetDetections(string id) { ... }

    [HttpPost("{id}/commit")]
    public async Task<ActionResult<CommitImportResponse>> Commit(string id, CommitImportRequest request) { ... }

    [HttpDelete("{id}")]
    public ActionResult Delete(string id) { ... }
}
```

El controller más fino de los seis: no tiene ninguna regla de negocio propia, solo sube el fichero a la sesión correcta (nueva, en `Create`; existente, en `AddFile`) y traduce el `FileAnalysisResult` ya calculado a la forma JSON del apartado 7.4. Toda la lógica de verdad —leer el fichero, encontrar la cabecera y las columnas, normalizar a movimientos— vive en `Import/FileAnalysis.cs` (ver [Import.es.md](./Import.es.md)); toda la gestión de la sesión en sí, en `Imports/` (ver [Imports.es.md](./Imports.es.md)).

**`IFormFile file` como parámetro, sin ningún atributo `[FromForm]` explícito.** ASP.NET Core reconoce `IFormFile`/`IFormFileCollection` como un caso especial y los vincula automáticamente a un campo `multipart/form-data` con el mismo nombre que el parámetro (`file`, tal cual pide el apartado 7.4: "sube un fichero (multipart, campo `file`)") — ni `[ApiController]` lo redirige a `[FromBody]` (la inferencia automática de origen de los parámetros deja los ficheros en paz) ni hace falta decorarlo a mano.

**No hay ninguna comprobación de tamaño aquí.** El límite de 10 MB del apartado 9.2 ya está cubierto dos veces, más abajo en la pila: Kestrel corta cualquier petición de más de 10 MB antes de que llegue a ningún controller (`ConfigureKestrel` en `Program.cs`), y `SpreadsheetReader.Read` (dentro de `FileAnalysis.Analyze`) ya lanza un `ArgumentException` con mensaje en español si, por lo que sea, llegara un contenido más grande — que el `ArgumentExceptionHandler` ya traduce a `400` igual que en cualquier otro controller. Añadir una tercera comprobación aquí sería repetir una regla que ya se cumple sin este controller tener que saber nada de ella.

**El 404 de sesión caducada es casi literal:**
```csharp
private ObjectResult SessionExpired() =>
    Problem(statusCode: StatusCodes.Status404NotFound, detail: "La importación ha caducado. Vuelve a subir el fichero.");
```
`Problem(...)` (el método heredado de `ControllerBase`), no `NotFound(new ProblemDetails {...})` a mano — `Problem` pasa por `ProblemDetailsFactory`, que es la pieza que de verdad aplica `SpanishProblemDetails.Customize` (el `Title` en español, entre otras cosas); construir el `ProblemDetails` a mano y devolverlo con `NotFound(...)` no pasa por esa fábrica y se quedaría sin la personalización. Desde la mini-fase G3, `UpdateMapping` reutiliza el mismo `SessionExpired()`; desde la G4, `GetDetections` también; desde la G5, `Delete` también; desde la H1, `Commit` también — cinco de los seis endpoints de este controller (todos salvo `Create`, que siempre arranca una sesión nueva y por tanto nunca tiene una que pueda haber caducado) comparten, literalmente, la misma comprobación y el mismo mensaje.

---

### `GetDetections` — mini-fase G4

```csharp
[HttpGet("{id}/detections")]
public ActionResult<ImportDetectionsResponse> GetDetections(string id)
{
    var session = sessions.Get(id);
    if (session is null) { return SessionExpired(); }

    var allMovements = session.Files.SelectMany(file => file.Analysis.Movements).ToList();
    var result = SessionDetection.Detect(allMovements, catalogService.Document);

    return Ok(ToDetectionsResponse(result));
}
```

El endpoint más corto de los cinco (sin contar `Delete`), y no por casualidad: junta los `Movement` ya calculados de **todos** los ficheros de la sesión (cada `ImportedFile.Analysis.Movements` ya salió de `FileAnalysis.Analyze` en su momento, mini-fase G1/G2/G3 — nada se vuelve a parsear aquí) y se los pasa enteros a `SessionDetection.Detect` (ver [Import.es.md](./Import.es.md)), que es quien de verdad ejecuta el apartado 9.6/9.7. `CatalogService`, ya inyectado en el constructor del controller desde esta mini-fase, aporta el único dato externo que le faltaba a `SessionDetection`: el catálogo cargado (`catalogService.Document`), el mismo objeto en memoria que usa `CatalogController` — sin ninguna consulta nueva ni ninguna copia.

**`ImportDetectionsResponse` lleva `detections`, `discarded` y `annualSuggestions`, tal cual el apartado 7.4** ("cobros detectados, descartados y anuales sugeridos"). `AnnualSuggestionsResponse` reutiliza `CatalogItem` directamente en su lista de `items` — mismo principio que ya usa `CatalogController` (ver más arriba): `CatalogItem` ya es, de por sí, la forma correcta de la respuesta, así que envolverlo en otro DTO solo para los elementos sugeridos no aportaría nada.

**Las respuestas son DTOs propios (`ImportSessionResponse`, `ImportedFileResponse`, `ImportColumnMappingResponse`, `MovementResponse`, en `DTO/`), nunca `FileAnalysisResult` ni `Movement` directamente** — mismo principio que el resto de la API: los tipos de `Import/` son el motor interno, no el contrato HTTP, y la forma de uno no tiene por qué atarse a la del otro (de hecho no lo está: `mapping` en la respuesta solo lleva los índices de columna, sin `dateFormat`/`decimalSeparator`/confianza, que salen como sus propios campos al mismo nivel que `mapping`, tal cual pide el ejemplo del apartado 7.4).

---

### `UpdateMapping` — mini-fase G3

```csharp
[HttpPut("{id}/files/{fileId}/mapping")]
public async Task<ActionResult<ImportedFileResponse>> UpdateMapping(string id, string fileId, UpdateImportMappingRequest request)
{
    var session = sessions.Get(id);
    if (session is null) { return SessionExpired(); }

    var file = session.Files.FirstOrDefault(f => f.Id == fileId);
    if (file is null) { return NotFound(); }

    var savedProfiles = await dbContext.ImportProfiles.ToListAsync();
    var mapping = request.Mapping is { } columns
        ? new ColumnMapping(columns.DateColumn, ..., DateFormat: null, DecimalSeparator: null, ImportConfidence.High)
        : null;

    file.Analysis = FileAnalysis.Analyze(file.Content, savedProfiles, sheetName: request.SheetName ?? file.Analysis.SelectedSheetName, mapping: mapping);

    return Ok(ToFileResponse(file));
}
```

**Dos `404` distintos, a propósito.** Una sesión que no existe o ha caducado usa `SessionExpired()` (el mensaje exacto del apartado 9.9); un `fileId` que no pertenece a esa sesión usa un `NotFound()` a secas — mismo patrón que `DeleteCharge` en `RecurringExpensesController` para un `chargeId` que no pertenece al gasto: el recurso padre sí existe, el hijo no, y no hay ningún mensaje especial que dar para eso.

**`request.SheetName ?? file.Analysis.SelectedSheetName`, nunca `null` a secas.** Si se pasara `null` directamente a `FileAnalysis.Analyze` cuando el usuario solo quiere corregir las columnas (sin tocar la hoja), `Analyze` volvería a ejecutar la selección automática de hoja — y, si el usuario ya había corregido la hoja en una llamada anterior, esa corrección se perdería sin que nadie la haya pedido. Pasar siempre la hoja actual como valor por defecto hace que "no decir nada sobre la hoja" signifique "deja la hoja como está", no "vuelve a adivinarla".

---

### `Delete` — mini-fase G5, cierra la mini-fase G entera

```csharp
[HttpDelete("{id}")]
public ActionResult Delete(string id)
{
    if (sessions.Get(id) is null) { return SessionExpired(); }
    sessions.Remove(id);
    return NoContent();
}
```

El endpoint más corto de todos, tal cual se esperaba al dejarlo para el final en el desglose de la mini-fase G: "cancela y borra la sesión" (apartado 7.4) es, literalmente, comprobar que existe y pedirle a `ImportSessionStore` que la quite de `IMemoryCache`. Mismo patrón de los demás controllers (`Delete` en `RecurringExpensesController`): `404` si no existe, `204 No Content` si se borra — sin cuerpo de respuesta, porque no hay nada que devolver sobre algo que ya no está.

**No hace falta ninguna transacción ni ningún `using` especial.** A diferencia de borrar un `RecurringExpense` (que toca la base de datos y necesita `SaveChangesAsync`), borrar una sesión de importación es una sola operación en memoria — `cache.Remove(...)` ya es atómica por sí misma, y no hay ningún otro recurso (fichero en disco, conexión abierta) que liberar aparte: los bytes de cada `ImportedFile.Content` viven solo dentro del propio objeto `ImportSession`, así que quitar la entrada de la caché ya los deja disponibles para el recolector de basura, sin ningún paso adicional.

---

### `Commit` — mini-fases H1-H3 (apartado 9.8), con fusión con gastos existentes, `priceChangeCandidates` y anuales sugeridos aceptados

```csharp
[HttpPost("{id}/commit")]
public async Task<ActionResult<CommitImportResponse>> Commit(string id, CommitImportRequest request)
{
    var session = sessions.Get(id);
    if (session is null) { return SessionExpired(); }

    var createdExpenseIds = new HashSet<int>();
    var updatedExpenseIds = new HashSet<int>();
    var priceChangeCandidates = new List<PriceChangeCandidateResponse>();

    await using var transaction = await dbContext.Database.BeginTransactionAsync();

    foreach (var detection in request.Detections)
    {
        var existingExpense = await FindExistingExpenseAsync(detection);

        if (existingExpense is null)
        {
            var expense = new RecurringExpense(name: detection.Name, kind: detection.Kind, ...);
            dbContext.RecurringExpenses.Add(expense);
            await dbContext.SaveChangesAsync(); // materializes expense.Id antes de que haga falta

            await AddNewChargesAsync(expense, detection.Movements);
            createdExpenseIds.Add(expense.Id);
        }
        else
        {
            await AddNewChargesAsync(existingExpense, detection.Movements);

            if (existingExpense.AmountMode == AmountMode.Fixed && existingExpense.Amount is { } currentAmount && currentAmount != detection.Amount)
            {
                priceChangeCandidates.Add(new PriceChangeCandidateResponse(existingExpense.Id, currentAmount, detection.Amount));
            }

            updatedExpenseIds.Add(existingExpense.Id);
        }
    }

    var newAnnualExpenses = new List<RecurringExpense>();
    foreach (var catalogId in request.AcceptedAnnualCatalogIds ?? [])
    {
        if (catalogService.FindById(catalogId) is not { } catalogItem) { continue; }

        var expense = NewExpenseFromCatalog(catalogItem);
        dbContext.RecurringExpenses.Add(expense);
        newAnnualExpenses.Add(expense);
    }

    await dbContext.SaveChangesAsync(); // materializes every new annual expense's Id
    await transaction.CommitAsync();

    foreach (var expense in newAnnualExpenses) { createdExpenseIds.Add(expense.Id); }

    sessions.Remove(id);

    return Ok(new CommitImportResponse(createdExpenseIds.ToList(), updatedExpenseIds.ToList(), priceChangeCandidates));
}
```

**El cuerpo de la petición no lleva ningún `detectionId`.** Las detecciones nunca se guardan entre peticiones — `SessionDetection.Detect` (mini-fase G4) las recalcula enteras en cada `GET .../detections`, con un `Guid` nuevo cada vez — así que no habría nada contra lo que buscar un `detectionId` llegado aquí. En su lugar, `CommitDetectionRequest` lleva los datos completos que la interfaz ya tenía del `GET` anterior, con los cambios del usuario ya aplicados encima (nombre, tipo, importe, intervalo, meses activos — exactamente los campos que el apartado 9.8 dice que se pueden tocar).

**`FindExistingExpenseAsync` decide crear o fusionar, por detección.** El apartado 9.8 dice literalmente "si ya existe un gasto con el mismo `catalogId`, o con el mismo nombre y tipo, no crea otro": primero busca por `catalogId` (cuando la detección trae uno — viene del catálogo, apartado 9.7), y solo si eso no encuentra nada, cae a buscar por nombre y tipo exactos. `catalogId` gana porque es una identidad explícita; una coincidencia de nombre+tipo es una pista más débil (dos "Netflix" de tipo `Subscription` casi seguro son el mismo servicio, pero no hay ninguna clave que lo garantice).

**`AddNewChargesAsync` es quien aplica "los duplicados se saltan por `DedupKey`".** Por cada movimiento de la detección, calcula su `DedupKey` (ver [Import.es.md](./Import.es.md)) y comprueba si ya existe un `ChargeRecord` con esa clave para ese gasto — si existe, lo salta; si no, lo crea. Esto es lo que hace seguro reimportar un extracto con movimientos solapados (el mes que ya se importó la vez anterior, por ejemplo): los cobros repetidos no se duplican, pase lo que pase con la fecha o el orden de las filas del fichero.

**`priceChangeCandidates` solo informa — nunca cambia `Amount` él mismo.** Cuando el gasto existente es `Fixed` y su `Amount` actual no coincide con `detection.Amount`, se añade un candidato al array de respuesta, pero el `RecurringExpense` no se toca. `detection.Amount` ya *es* "el último importe importado" cuando el modo es `Fixed` — lo fija `DetectionAssembly.DetermineDisplayAmount` (apartado 9.6, paso 5) — así que no hace falta recorrer `detection.Movements` por separado para encontrar el cobro más reciente. La interfaz es quien decide: si el usuario acepta el cambio de precio, hace el `PUT /api/expenses/{id}` normal, que es quien de verdad llama a `RecurringExpense.ChangeAmount` y genera el registro en `PriceHistory` (ver la sección `Update` más abajo).

**`SaveChangesAsync` se llama dos veces por detección nueva, no una**, y es a propósito: `ChargeRecord` fija `RecurringExpenseId` en el propio constructor, leyéndolo de `recurringExpense.Id` — que todavía es `0` si el gasto no se ha guardado antes. Guardar el `RecurringExpense` nada más añadirlo (antes de construir ningún `ChargeRecord` para él) garantiza que `expense.Id` ya es el id real generado por SQLite cuando hace falta, en vez de confiar en que el mecanismo de *fixup* de EF Core lo corrija más tarde por su cuenta. Cuando la detección fusiona con un gasto existente, este paso no hace falta — `existingExpense.Id` ya es un valor real, leído de la base de datos.

**La transacción (`BeginTransactionAsync`/`CommitAsync`) es la primera de todo el proyecto.** El apartado 9.8 lo pide explícitamente ("para cada detección aceptada, dentro de una transacción") porque confirmar una importación puede crear o actualizar varios gastos con sus cobros a la vez — si algo fallara a mitad (una regla de validación del dominio en la tercera detección, por ejemplo), lo ya guardado de las dos primeras no debe quedarse a medias en la base de datos. `await using` deshace la transacción automáticamente si el método sale por una excepción sin haber llegado a `CommitAsync`.

**`HashSet<int>` para los ids, no `List<int>`**, por si dos detecciones del mismo cuerpo resolvieran al mismo gasto existente — un caso improbable, pero que de ocurrir no debe devolver el mismo id duplicado dos veces en `UpdatedExpenseIds`.

**Los anuales aceptados (mini-fase H3) reutilizan el mismo camino que un alta manual desde el catálogo.** `NewExpenseFromCatalog` es, literalmente, `RecurringExpensesController.NewExpenseFrom` sin ninguna petición que sobreescriba nada — ni `Amount` ni `AnchorDate` se fijan, así que el gasto nace incompleto (`RecurringExpense.IsIncomplete`), tal cual pide el apartado 9.7 ("se proponen sin importe y sin fecha... se crean como gastos incompletos con los valores por defecto del catálogo"). Un `catalogId` que ya no existe en el catálogo (`catalogService.FindById` devuelve `null`) se salta sin más — no hay nombre ni tipo con los que construir nada sensato, y la interfaz solo debería enviar ids que vio en la propia respuesta de `GET .../detections`.

**Sin comprobación de "ya existe", a diferencia de las detecciones.** El bloque de arriba fusiona por `catalogId`/nombre+tipo porque viene acompañado de cobros reales que hay que colocar en algún gasto; los anuales aceptados no traen ningún cobro — no hay nada que fusionar. Por eso se comporta exactamente como un alta manual desde el catálogo (`POST /api/expenses` con `catalogId`), que tampoco comprueba duplicados: no hay ningún índice único sobre `CatalogId` en la base de datos, así que aceptar la misma sugerencia anual dos veces crea dos gastos, igual que darlos de alta a mano dos veces.

**`SaveChangesAsync` se llama una sola vez para todos los anuales, al final**, no uno por uno dentro del bucle — a diferencia de una detección nueva, aquí no hace falta `ChargeRecord` ninguno que necesite leer `expense.Id` antes de tiempo, así que basta con guardar la lista de gastos recién añadidos (`newAnnualExpenses`) y leer sus ids reales justo después de la única llamada a `SaveChangesAsync` de cierre.

**`IsDemo` (Fase 7, mini-fase C, apartado 11.4)**: una sola llamada a `dbContext.IsDemoActiveAsync()` (ver [Persistence.es.md](./Persistence.es.md)) al principio del método entero, reutilizada en los tres sitios que crean algo nuevo — el gasto sin fusionar (más arriba), `AddNewChargesAsync` (que ganó un parámetro `isDemo`, aplicado igual se fusione o no) y `NewExpenseFromCatalog` — porque "¿está la demo activa?" no puede cambiar a mitad de la misma petición.

**El `ColumnMapping` que arma este método no lleva `DecimalSeparator` puesto a mano.** Se construye con `DecimalSeparator: null` y es `FileAnalysis.Analyze` quien lo rellena a partir del contenido (ver [Import.es.md](./Import.es.md), mini-fase G3) — el controller no necesita saber nada sobre separadores decimales, solo sobre qué columna es cuál. `Confidence` sí se fija aquí mismo, siempre en `High`: una asignación que acaba de corregir el propio usuario está, por definición, confirmada — `NeedsConfirmation` (que no es más que `Confidence == Low`) sale en `false` como consecuencia directa, sin necesitar su propio campo.

---

## `CalendarController.cs` (Fase 5, mini-fase D, apartado 11.3/7.4 — cierra la Fase 5 entera)

```csharp
[ApiController]
[Route("api")]
public class CalendarController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider) : ControllerBase
{
    [HttpGet("calendar.ics")]
    public async Task<ActionResult> Get()
    {
        var expenses = await dbContext.RecurringExpenses.AsNoTracking().ToListAsync();
        var expenseIds = expenses.Select(expense => expense.Id).ToList();

        var chargesByExpense = (await dbContext.ChargeRecords.AsNoTracking()
            .Where(charge => expenseIds.Contains(charge.RecurringExpenseId))
            .ToListAsync())
            .ToLookup(charge => charge.RecurringExpenseId);

        var settings = await dbContext.AppSettings.AsNoTracking().FirstOrDefaultAsync() ?? new AppSettings();
        var now = timeProvider.GetUtcNow();

        var ics = IcsCalendarBuilder.Build(expenses, chargesByExpense, DateOnly.FromDateTime(now.UtcDateTime), settings.ReminderDaysBefore, settings.ReminderHour, now);

        return File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", "subscription-manager.ics");
    }
}
```

Un controller nuevo, pequeñísimo, solo para `GET /api/calendar.ics` — "el calendario completo" del apartado 7.4 no pertenece a ningún recurso concreto (no es "los gastos", no es "las importaciones"), así que no tenía sitio natural dentro de ningún controller ya existente; es la misma razón por la que `SummaryController`/`ForecastController` son controllers propios de una sola acción cada uno, en vez de métodos sueltos colgados de `RecurringExpensesController`.

**La única diferencia real con `RecurringExpensesController.GetCalendar` es qué lista de gastos se pasa a `IcsCalendarBuilder.Build`.** Aquí es `dbContext.RecurringExpenses.AsNoTracking().ToListAsync()` entero, sin ningún filtro por `Status` — igual que ya hace `SummaryController.Get()` (ver más arriba): los gastos `Paused`/`Cancelled`/incompletos no quedan fuera a propósito, simplemente `RecurringExpenseOccurrences`/`UpcomingEventCalculator` ya no les generan cobros futuros, así que no aportan ningún `VEVENT` por su cuenta.

**Mismo patrón de cabeceras de respuesta que `RecurringExpensesController.GetCalendar`**: `File(bytes, "text/calendar; charset=utf-8", "subscription-manager.ics")`, con el mismo nombre de fichero literal para los dos endpoints — el apartado 11.3 solo da un nombre de fichero, sin distinguir entre "completo" y "de un gasto".

---

## `BackupController.cs` (Fase 6, mini-fase A, apartado 11.1/7.4)

```csharp
[ApiController]
[Route("api/backup")]
public class BackupController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider, IOptions<JsonOptions> jsonOptions) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult> Get()
    {
        var settings = await dbContext.AppSettings.AsNoTracking().FirstOrDefaultAsync() ?? new AppSettings();
        var expenses = await dbContext.RecurringExpenses.AsNoTracking().ToListAsync();
        var expenseIds = expenses.Select(expense => expense.Id).ToList();

        var chargesByExpense = (await dbContext.ChargeRecords.AsNoTracking().Where(charge => expenseIds.Contains(charge.RecurringExpenseId)).ToListAsync())
            .ToLookup(charge => charge.RecurringExpenseId);
        var priceHistoryByExpense = (await dbContext.PriceHistories.AsNoTracking().Where(history => expenseIds.Contains(history.RecurringExpenseId)).ToListAsync())
            .ToLookup(history => history.RecurringExpenseId);
        var importProfiles = await dbContext.ImportProfiles.AsNoTracking().ToListAsync();

        var exportedAt = timeProvider.GetUtcNow().UtcDateTime;
        var document = BackupBuilder.Build(settings, expenses, chargesByExpense, priceHistoryByExpense, importProfiles, exportedAt);

        var json = JsonSerializer.SerializeToUtf8Bytes(document, jsonOptions.Value.JsonSerializerOptions);

        return File(json, "application/json; charset=utf-8", $"subscription-manager-{exportedAt:yyyy-MM-dd}.json");
    }
}
```

Ver [Backup.es.md](./Backup.es.md) para el detalle de `BackupBuilder`/`BackupDocument`. Dos cosas propias de este controller, no de ese módulo puro:

**`IOptions<Microsoft.AspNetCore.Mvc.JsonOptions>` inyectado en vez de construir un `JsonSerializerOptions` a mano.** `File(byte[], ...)` no pasa por el formateador de salida normal (el que aplicaría solo, sin pedírselo, las convenciones JSON de `Program.cs`: camelCase, enums como su nombre de miembro) — hay que serializar a mano con `JsonSerializer.SerializeToUtf8Bytes`, y la única forma de no duplicar esa configuración (con el riesgo de que las dos diverjan algún día) es inyectar la instancia que ASP.NET Core ya configuró.

**`exportedAt` se lee una sola vez y se usa dos veces**: como el `ExportedAt` del documento y como la fecha del nombre del fichero — tienen que ser el mismo instante exacto, no dos llamadas distintas a "qué hora es ahora".

### `Restore(IFormFile file)` — `POST /api/backup/restore` (Fase 6, mini-fase B)

Ver [Backup.es.md](./Backup.es.md) para el detalle línea a línea de los cuatro pasos del apartado 11.1 (validar, copiar el `.db`, borrar y recargar en una transacción, deshacer todo si algo falla). Resumen de las decisiones propias de este endpoint:

- **La validación de `format`/`version` va antes que cualquier efecto secundario** — un fichero corrupto o de otra versión se rechaza con `400` sin haber tocado el disco ni la base de datos.
- **`PRAGMA wal_checkpoint(FULL)` antes de la copia de seguridad**, porque SQLite en modo WAL puede tener escrituras recientes solo en el fichero `-wal` — sin este paso, la copia de seguridad podría no ser completa.
- **`DatabaseMigrationService.BackUpNow`**, el mismo método que ya usaba el arranque de la app antes de una migración pendiente, ahora público y reutilizado aquí.
- **`ExecuteDeleteAsync` por tabla**, en orden hijos-antes-que-padres, en vez de cargar y borrar entidad a entidad.
- **Los ids nacen nuevos**; `PriceHistory.ChangedAt` es la única marca de tiempo que sí se restaura exacta (vía su constructor `internal`), porque es un dato real (el corte de 12 meses del apartado 5.6), no solo metadatos de administración como `CreatedAt`/`UpdatedAt`/`LastUsedAt`.
- **El estado de cada gasto se restaura con `ChangeStatus`** después de construirlo, porque el constructor siempre empieza en `Active` — y solo cuando el estado de la copia es distinto de `Active`, porque `ChangeStatus` rechaza pedir el mismo estado que ya hay.

---

## `WallosImportController.cs` (Fase 6, mini-fase D, apartado 11.2/7.4 — cierra la Fase 6 entera)

```csharp
[ApiController]
[Route("api/import/wallos")]
public class WallosImportController(SubscriptionManagerDbContext dbContext, CatalogService catalogService) : ControllerBase
{
    [HttpPost("preview")]
    public async Task<ActionResult<WallosPreviewResponse>> Preview(IFormFile file) { ... }

    [HttpPost("commit")]
    public async Task<ActionResult<WallosCommitResponse>> Commit(WallosCommitRequest request) { ... }
}
```

Ver [Wallos.es.md](./Wallos.es.md) para el detalle línea a línea de los dos endpoints y de todo el motor de mapeo que `Preview` llama (`WallosImportMapping.ParseAndMap`). Resumen de las decisiones clave:

- **Sin ninguna sesión** (a diferencia de `ImportsController`, apartado 9.9): `Commit` recibe la lista entera de candidatos elegidos, ya editados, igual que `ImportsController.Commit` recibe detecciones completas en vez de un id a buscar.
- **`Preview` sube el fichero como `multipart/form-data`**, igual que `POST /api/imports` y `POST /api/backup/restore` — un único patrón para "sube un fichero" en todo el proyecto.
- **`Commit` nunca crea ningún `ChargeRecord`** (Wallos no da historial de cobros, solo una fecha de referencia) **ni fusiona con un gasto ya existente** (el apartado 11.2 no lo pide, a diferencia del importador bancario).
- **`AmountMode.Fixed` se fija a mano**, no es un campo de la respuesta de `Preview` — Wallos solo da un precio único, nunca una variación que justificara otro modo.
- **`IsDemo` (Fase 7, mini-fase C)**: `dbContext.IsDemoActiveAsync()` una sola vez al principio de `Commit`, pasado a cada `RecurringExpense` del bucle — el mismo patrón que `ImportsController.Commit`.

---

## `DemoController.cs` (Fase 7, mini-fase B, apartado 11.4/7.4)

Ver [Demo.es.md](./Demo.es.md) para el detalle línea a línea de `Post`/`Delete` y de `DemoDataset`/`DemoSeeder` (mini-fase A). Resumen de las decisiones clave:

- **`Post` exige que no exista ningún gasto**, de cualquier tipo — `409 Conflict`, no `400`, porque el problema es el estado del servidor, no el cuerpo de la petición (que no tiene).
- **`Delete` solo borra `RecurringExpenses.Where(IsDemo)`**, sin ningún segundo borrado de `ChargeRecord` aparte — el `ON DELETE CASCADE` real del esquema SQLite (ver [Persistence.es.md](./Persistence.es.md)) ya se encarga del resto.
- **`EnableDemo()`/`DisableDemo()`** (nuevos en `AppSettings`, ver [Domain.es.md](./Domain.es.md)) mutan la fila de ajustes existente, nunca la sustituyen.

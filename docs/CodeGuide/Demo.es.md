# 🔬 Guía de Código — `Demo/`

[← Índice](./CodeGuide.es.md)

El modo demo (apartado 11.4) — Fase 7, completa en sus 3 mini-fases. El dataset de 14 gastos del apartado 6 ("Juego de datos de prueba (y de la demo)"), con sus fechas desplazadas para que siempre parezca actual, los dos endpoints que lo activan/desactivan, y la propagación de `IsDemo` a todo lo que el usuario cree mientras dura.

---

## `DemoDataset.cs`

```csharp
public static class DemoDataset
{
    public static readonly DateOnly ReferenceDate = new(2026, 11, 20);

    public static IReadOnlyList<DemoExpenseSeed> Build(DateOnly today, CatalogDocument catalog)
    {
        var shiftDays = today.DayNumber - ReferenceDate.DayNumber;

        DateOnly Shift(DateOnly date) => date.AddDays(shiftDays);
        // ... un RecurringExpense por fila de la tabla del apartado 6, con color/icono del catálogo ...
    }
}
```

**El apartado 6 es, literalmente, el mismo dataset que el 11.4 pide para la demo — una sola función los cubre a los dos.** El apartado 6 lo llama "juego de datos de prueba (y de la demo)" en su propio título; sus "resultados esperados" (tabla de aceptación) son, a la vez, los números contra los que se valida todo el motor de cálculo de la Fase 2 aquí (ver `DemoDatasetTests`, más abajo) y los que verá cualquiera que pruebe el modo demo real.

**El desplazamiento es una resta de `DayNumber`, no una comparación de componentes año/mes/día.** `today.DayNumber - ReferenceDate.DayNumber` da directamente el número de días de diferencia (positivo o negativo) entre las dos fechas — `DateOnly.DayNumber` ya es "días desde una fecha fija", así que restar dos de ellos **es** la diferencia en días, sin tener que lidiar con meses de distinta longitud ni años bisiestos a mano.

**`Shift`/`ShiftDateTime` son funciones locales, no métodos de la clase.** Capturan `shiftDays` por clausura — ya calculado una sola vez al principio de `Build` — así que cada fecha del dataset solo tiene que escribir `Shift(unaFecha)` en vez de repetir la resta en cada sitio. `ShiftDateTime` existe aparte porque `PriceHistory.ChangedAt` es un `DateTime`, no un `DateOnly` — desplazarlo necesita `AddDays` sobre el tipo correcto.

**Cada fecha del dataset está escrita tal cual aparece en la tabla del apartado 6** (p. ej. `new DateOnly(2026, 12, 18)` para la fecha de referencia de Netflix) **y se desplaza justo antes de usarse**, nunca al revés — así el código se lee exactamente igual que la tabla de la especificación, fila a fila, y cualquiera que la tenga delante puede comprobar cada número a simple vista.

**El color, el icono y el `catalogId` de los 14 gastos salen siempre del catálogo real** (`catalog.Items.First(item => item.Id == id)`), nunca escritos a mano — el apartado 11.4 lo pide explícitamente ("Colores e iconos: los del catálogo"), y los 14 nombres del dataset tienen los 14 coincidiendo exactamente con un id del catálogo embebido (comprobado a mano antes de escribir este fichero). El **tipo** (`Kind`) y el **intervalo**, en cambio, vienen literalmente de la tabla del apartado 6, no del catálogo — para `IBI` en concreto los dos difieren a propósito: el catálogo lo da como "1 año", pero el apartado 6 lo quiere como "1 mes" con `ActiveMonths` restringido a junio y noviembre (dos cobros al año, modelados como mensual-pero-solo-en-esos-meses, el mismo mecanismo que ya usa `Extraescolares`) — la tabla del dataset es la que manda aquí, el catálogo solo presta el color y el icono.

**Solo `Seguro de hogar` lleva cobros históricos y un cambio de precio** — es el único de los 14 con esa columna rellena en la tabla del apartado 6. Sus 4 `ChargeRecord` (2023 a 2026, 241,80 → 286,00) sirven para `totalPaid` (`ExpensePriceInfoCalculator`, su suma exacta: 1.039,20 €); el `DemoPriceChange` (262,40 → 286,00) es, aparte, el único `PriceHistory` de todo el dataset — sin él, `priceChange` saldría `null` a pesar de que los cobros sí reflejan la subida, porque `ExpensePriceInfoCalculator` calcula el *badge* de cambio de precio a partir de `PriceHistory`, no recorriendo `ChargeRecord` por su cuenta.

**`DemoExpenseSeed` separa "el gasto ya construido" de "lo que necesita que el gasto tenga ya un id real".** Un `RecurringExpense` recién construido en memoria tiene `Id == 0` — pero `ChargeRecord`/`PriceHistory` fijan su propia clave foránea leyendo `recurringExpense.Id` en su propio constructor (la misma trampa documentada ya varias veces, Fase 4 en adelante). `DemoDataset.Build` no puede guardar nada por su cuenta (es puro, sin base de datos), así que deja los cobros/el cambio de precio como datos sueltos (`DemoCharge`/`DemoPriceChange`) para que quien sí tiene acceso a la base de datos (`DemoSeeder`, más abajo) los adjunte en el momento correcto.

---

## `DemoSeeder.cs`

```csharp
public static class DemoSeeder
{
    public static async Task<IReadOnlyList<RecurringExpense>> SeedAsync(SubscriptionManagerDbContext dbContext, DateOnly today, CatalogDocument catalog)
    {
        var seeds = DemoDataset.Build(today, catalog);

        foreach (var seed in seeds)
        {
            dbContext.RecurringExpenses.Add(seed.Expense);
            await dbContext.SaveChangesAsync(); // materializa el id antes de que haga falta

            foreach (var charge in seed.Charges) { dbContext.ChargeRecords.Add(new ChargeRecord(seed.Expense, charge.Date, charge.Amount, ChargeSource.Demo, isDemo: true)); }
            if (seed.PriceChange is { } priceChange) { dbContext.PriceHistories.Add(new PriceHistory(seed.Expense, priceChange.OldPrice, priceChange.NewPrice, priceChange.ChangedAt)); }
        }

        await dbContext.SaveChangesAsync();
        return seeds.Select(seed => seed.Expense).ToList();
    }
}
```

**`SaveChangesAsync` una vez por gasto, antes de construir sus cobros** — el mismo patrón ya establecido desde la Fase 4 (H1/H2 del importador bancario) y reutilizado en la Fase 6 (restaurar backup): guardar el `RecurringExpense` nada más añadirlo garantiza que `expense.Id` ya es el id real de SQLite cuando `ChargeRecord`/`PriceHistory` lo necesitan, sin confiar en el *fixup* automático de EF Core.

**`PriceHistory` se construye con su constructor `internal` de cuatro argumentos**, el que acepta `changedAt` explícito — el público siempre pone `DateTime.UtcNow`. Es el mismo constructor (y la misma razón) que ya usa `BackupController.Restore` (Fase 6): `ChangedAt` es un dato real (el corte de 12 meses del apartado 5.6), no basta con "ahora mismo".

**Sin ninguna transacción propia.** A diferencia de `ImportsController.Commit`/`BackupController.Restore`, `SeedAsync` no abre ninguna transacción — deja esa decisión a quien lo llame, igual que esos dos ya hacían (la transacción vive en el controller, nunca en el motor puro). `POST /api/demo` (mini-fase B) será quien decida envolver la llamada en una.

**`ChargeSource.Demo`, no `Manual`.** El enum ya tenía este valor reservado desde la Fase 1, sin usar hasta ahora — exactamente para este caso.

---

## `DemoController.cs` — mini-fase B

```csharp
[ApiController]
[Route("api/demo")]
public class DemoController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider, CatalogService catalogService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult> Post()
    {
        if (await dbContext.RecurringExpenses.AnyAsync())
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, detail: "El modo demo solo se puede activar si no hay ningún gasto.");
        }

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        await DemoSeeder.SeedAsync(dbContext, today, catalogService.Document);

        var settings = await dbContext.AppSettings.FirstOrDefaultAsync();
        if (settings is null) { settings = new AppSettings(); dbContext.AppSettings.Add(settings); }
        settings.EnableDemo();

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }

    [HttpDelete]
    public async Task<ActionResult> Delete()
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        await dbContext.RecurringExpenses.Where(expense => expense.IsDemo).ExecuteDeleteAsync();

        var settings = await dbContext.AppSettings.FirstOrDefaultAsync();
        if (settings is not null) { settings.DisableDemo(); await dbContext.SaveChangesAsync(); }

        await transaction.CommitAsync();

        return NoContent();
    }
}
```

**`Post` comprueba "¿hay algún gasto?" antes de hacer nada más** — el apartado 11.4 lo deja explícito ("`POST /api/demo` solo funciona si no hay ningún gasto"), sin distinguir `IsDemo` o no: con cualquier gasto ya presente, real o de una demo anterior sin desactivar del todo, la petición se rechaza con `409 Conflict` (el primer uso de ese código en todo el proyecto vía `Problem(...)`, que por eso ganó su propia traducción en `SpanishProblemDetails`, ver [Infrastructure.es.md](./Infrastructure.es.md)) — nunca con `400`, porque no hay nada malo en el cuerpo de la petición (no tiene cuerpo), es el **estado** del servidor el que no lo permite todavía.

**`Delete` solo borra `RecurringExpenses.Where(IsDemo)` — sin ningún segundo borrado de `ChargeRecords` por su cuenta.** A diferencia del doble filtro defensivo de `BackupBuilder` (Fase 6, un filtro en memoria, prácticamente gratis), aquí un segundo `ExecuteDeleteAsync` sería una ida y vuelta real a la base de datos para un caso que no puede ocurrir de verdad: el único sitio que crea un `ChargeRecord` con `IsDemo = true` es `DemoSeeder`, y siempre lo hace colgado de un `RecurringExpense` que también nace `IsDemo`. El borrado en cascada configurado de verdad a nivel de base de datos (`ON DELETE CASCADE`, confirmado en la migración inicial — ver [Persistence.es.md](./Persistence.es.md)) ya se encarga de los `ChargeRecord`/`PriceHistory` de cada gasto borrado, sin que EF Core necesite tenerlos cargados en memoria para ello — `ExecuteDeleteAsync` nunca los carga, pero el `ON DELETE CASCADE` del esquema SQLite actúa igual.

**`EnableDemo()`/`DisableDemo()` se llaman sobre la fila de ajustes que ya hubiera (o una nueva, si todavía no existía ninguna) — nunca se sustituye el objeto `AppSettings` entero.** Ninguno de los dos borra la fila; mutan sus campos in situ, igual que cualquier otro mutador de la clase (ver [Domain.es.md](./Domain.es.md)).

---

## Mini-fase C — propagar `IsDemo` a lo que el usuario cree mientras dura la demo

No hay ningún fichero nuevo en `Demo/` para esta mini-fase — es, literalmente, "tocar cuatro sitios ya existentes", no un motor propio. El único código nuevo compartido es un método de extensión:

```csharp
public static Task<bool> IsDemoActiveAsync(this SubscriptionManagerDbContext dbContext) =>
    dbContext.AppSettings.AsNoTracking().Select(settings => settings.IsDemo).FirstOrDefaultAsync();
```

(`Infrastructure/Persistence/SubscriptionManagerDbContextExtensions.cs`, ver el detalle completo en [Persistence.es.md](./Persistence.es.md)) — una sola pregunta, "¿está la demo activa ahora mismo?", reutilizada por los cuatro sitios que el apartado 11.4 obliga a tocar:

- **`RecurringExpensesController.Create`**: `var isDemo = await dbContext.IsDemoActiveAsync();` antes de construir el gasto, pasado a `NewExpenseFrom` (que ganó un parámetro `isDemo = false` con valor por defecto, para que `Preview` — que nunca guarda nada — no necesite preguntárselo nunca).
- **`RecurringExpensesController.RegisterCharge`**: la misma pregunta, pasada al `ChargeRecord` nuevo.
- **`ImportsController.Commit`**: una sola llamada a `IsDemoActiveAsync()` al principio del método, reutilizada tanto para el gasto nuevo de una detección sin fusionar (mini-fase H1) como para `AddNewChargesAsync` (que ganó un parámetro `isDemo`, mini-fase H2 — se aplica igual tanto si el cobro acaba en un gasto recién creado como si se fusiona con uno ya existente) y para `NewExpenseFromCatalog` (los anuales aceptados, mini-fase H3).
- **`WallosImportController.Commit`**: igual que `ImportsController`, una sola llamada al principio, pasada al `RecurringExpense` de cada candidato.

**Por qué una sola llamada por petición, no una por cada gasto/cobro que se cree dentro del mismo commit.** Tanto el importador bancario como el de Wallos pueden crear varios gastos en una sola petición — "¿está la demo activa?" no puede cambiar a mitad de esa misma petición (nadie más puede llamar a `POST`/`DELETE /api/demo` de verdad en paralelo en una app local de un solo usuario), así que preguntarlo una vez y reutilizar el valor es, a la vez, más simple y evita N consultas idénticas a la misma fila.

**Ningún camino de fusión (`FindExistingExpenseAsync`, mini-fase H2) necesitó ningún cambio.** Si la demo está activa, los únicos gastos que pueden existir ya son, por construcción, gastos de la demo (`POST /api/demo` exige que no exista ninguno para empezar, y todo lo que se cree después también se marca `IsDemo`) — así que fusionarse con uno ya existente mientras la demo está activa siempre fusiona con otro gasto demo, y el cobro nuevo que se le añade ya se está marcando `IsDemo` igual, por la misma variable `isDemo` que ya se calculó al principio del método.

---

## `DemoDatasetTests.cs` / `DemoDatasetBuildTests.cs` — el test de aceptación más fuerte del proyecto

`DemoDatasetTests` siembra el dataset de verdad contra una base de datos SQLite real en memoria (no objetos sueltos: `ChargeCycleCalculator` y compañía agrupan por el id real, generado por la base de datos, de cada gasto — construir los 14 `RecurringExpense` a mano sin guardarlos los dejaría a todos con `Id == 0`, mezclando los cobros de unos con otros en cualquier `ILookup`), con "hoy" fijado exactamente al 20 de noviembre de 2026 del propio dataset — desplazamiento cero — y después llama a todos los calculadores de la Fase 2/3 (`ExpensesSummaryCalculator`, `ForecastCalculator`, `CancellationDeadlineCalculator`, `ExpensePriceInfoCalculator`, `ChargeCycleCalculator`) para comprobar, cifra por cifra, la tabla de "Resultados esperados" del apartado 6 entera: total anual y mensual, totales por tipo, la hucha (total y los 6 elementos detallados), los próximos 30 días, las cifras de nómina, los 4 meses de la previsión, las dos fechas límite de los seguros, la subida de precio y el total pagado del seguro de hogar, y el anillo de días de Agua/Comunidad/IBI/Seguro de hogar. Las 15 comprobaciones pasaron a la primera, sin ningún ajuste — la validación más fuerte que ha tenido el motor de cálculo hasta ahora, porque cada número esperado viene literalmente de la especificación, no de volver a derivar la misma fórmula que se está probando.

`DemoDatasetBuildTests` cubre, aparte y de forma pura (sin base de datos), lo que un desplazamiento cero no puede demostrar por sí solo: que `Build` con un desplazamiento real (+10 días en los tests) mueve de verdad la fecha de referencia, el fin de promoción de Fibra y móvil, y las 4 fechas de cobro histórico más el `ChangedAt` del cambio de precio de Seguro de hogar — todas por igual, el mismo número de días.

`DemoEndpointsTests` (mini-fases B y C) cubre los dos endpoints a nivel HTTP: que `POST` siembra los 14 gastos y activa los ajustes de la demo; el `409` cuando ya existe un gasto; que `DELETE` borra todo lo `IsDemo` y devuelve los ajustes a sus valores por defecto; que un gasto real, no demo, sobrevive a un `DELETE /api/demo`; y, de la mini-fase C, que crear un gasto a mano, registrar un cobro a mano, confirmar una importación bancaria y confirmar una importación de Wallos marcan todos `IsDemo` cuando la demo está activa (y que crear un gasto sin la demo activa no lo marca). El test de la importación bancaria usa un concepto inventado que no coincide con ningún elemento del catálogo, a propósito — para que el commit cree siempre un gasto nuevo y no se fusione por accidente con uno de los 14 ya sembrados por la demo. `AppSettingsTests` (Fase 1, ampliado aquí) cubre `EnableDemo`/`DisableDemo` directamente sobre la entidad: la nómina exacta que fija `EnableDemo`, que deja los avisos tal cual estaban, y que `DisableDemo` repone de verdad cada campo a su valor por defecto.

# 🔬 Guía de Código — Backend y Base de Datos

> Referencia exhaustiva, para programador, de **todo** el código del backend, método a método y a menudo línea a línea. Distinta de [`Concepts.md`](../Concepts/Concepts.es.md) (introducción conceptual, para quien no lee código) y de [`Architecture.md`](../Architecture/Architecture.es.md) (diagramas de alto nivel, sin entrar en el cuerpo de cada método). Aquí se explica **qué hace cada línea y por qué**. Solo backend + base de datos; el frontend (Fase 8, ya empezada) tiene su propia guía equivalente en [Frontend.es.md](./Frontend.es.md).
>
> Estado del código documentado: **Fases 1 a 7 completas**. Fase 1: modelo, migración, CRUD de `RecurringExpensesController` en `/api/expenses`. Fase 2 (mini-fases A a H): `Calculation/` tiene todo el apartado 5, ver [Calculation.es.md](./Calculation.es.md); expuesto por cuatro controllers, ver [Controllers.es.md](./Controllers.es.md). Fase 3 (mini-fases A a C): el catálogo embebido de 33 servicios (apartado 10), sus endpoints y `catalogId` en `POST /api/expenses`, ver [Catalog.es.md](./Catalog.es.md). Fase 4 — el importador de extractos (apartado 9), la fase más grande, troceada en 8 mini-fases — mini-fases A a F hechas: lectura de `.xlsx`/`.xls`/`.csv` a una cuadrícula de celdas (apartado 9.2), parseo de fechas e importes (apartado 9.5), cabecera y asignación de columnas (apartados 9.3 y 9.4), normalización de filas a movimientos con deduplicación entre ficheros (resto del apartado 9.5), la detección de cobros recurrentes completa (apartado 9.6), y los anuales sugeridos cuando el extracto cubre menos de 13 meses (apartado 9.7), ver [Import.es.md](./Import.es.md); mini-fase G completa (G1: `FileAnalysis.cs` y la capa de sesión en `Imports/`, ver [Imports.es.md](./Imports.es.md); G2 a G5: `ImportsController` entero — `POST /api/imports`, `POST /api/imports/{id}/files`, `PUT .../mapping`, `GET .../detections` y `DELETE /api/imports/{id}`, ver [Controllers.es.md](./Controllers.es.md)); mini-fase H completa, con ella se cierra la Fase 4 entera (H1: `POST /api/imports/{id}/commit` crea gastos y cobros nuevos dentro de una transacción; H2: la misma petición fusiona con un gasto existente por `catalogId` o por nombre+tipo, salta cobros duplicados por `DedupKey` y reporta `priceChangeCandidates` sin tocar el precio; H3: acepta los `catalogId` de los anuales sugeridos marcados, creando un gasto incompleto con los valores por defecto del catálogo por cada uno, igual que un alta manual) — 2026-12-21. Fase 5 (apartado 11.3, calendario ICS) en curso, troceada en 4 mini-fases — A hecha: `Calendar/IcsFormatting.cs` escapa los caracteres significativos de RFC 5545 (`\`, `;`, `,`, saltos de línea) y pliega una línea de contenido a 75 octetos sin partir caracteres UTF-8; B hecha: `Calendar/IcsEventBuilder.cs` construye el bloque `VEVENT` de un cobro futuro o de uno de los cuatro tipos de `Calculation/UpcomingEventCalculator` (fecha límite, fin de promoción/prueba/permanencia), con su `UID` estable, fechas de día completo, `SUMMARY`/`DESCRIPTION` exactos de la spec y el `VALARM` con el disparador calculado a partir de `ReminderDaysBefore`/`ReminderHour`; C hecha: `Calendar/IcsCalendarBuilder.cs` ensambla el documento entero (cabecera fija, un `VEVENT` por cobro futuro y por evento de `UpcomingEventCalculator` dentro de una ventana de 12 meses, pie, todo plegado a 75 octetos), con un único método que sirve tanto "todos los gastos" como "un gasto solo" — `UpcomingEventCalculator` ganó un parámetro `horizon` opcional para esto, sin tocar sus llamadores anteriores (ver [Calculation.es.md](./Calculation.es.md)); D hecha, con ella se cierra la Fase 5 entera: `GET /api/calendar.ics` (`CalendarController.cs`, nuevo) y `GET /api/expenses/{id}/calendar.ics` (`RecurringExpensesController.GetCalendar`) devuelven el `.ics` con `Content-Type: text/calendar; charset=utf-8` y `Content-Disposition: attachment; filename="subscription-manager.ics"` — ver [Calendar.es.md](./Calendar.es.md) y [Controllers.es.md](./Controllers.es.md). Fase 6 (apartado 11.1/11.2, copia de seguridad y Wallos) en curso, troceada en 4 mini-fases — A hecha: `Backup/BackupDocument.cs`/`BackupBuilder.cs` arman la copia de seguridad entera (ajustes, gastos con sus cobros e historial, perfiles de importación guardados), excluyendo todo lo `IsDemo`, sin usar ningún campo calculado de la Fase 2; `GET /api/backup` la descarga como `.json` con nombre fechado; B hecha: `POST /api/backup/restore` valida `format`/`version`, copia el `.db` a `backups/` (reutilizando `DatabaseMigrationService.BackUpNow`, ahora público) tras forzar un `PRAGMA wal_checkpoint(FULL)`, y borra todo y recarga la copia dentro de una transacción — los ids nacen nuevos en la restauración, pero `PriceHistory.ChangedAt` sí se conserva exacto (su propio constructor `internal`), porque de él depende el corte de 12 meses del apartado 5.6, ver [Backup.es.md](./Backup.es.md) y [Persistence.es.md](./Persistence.es.md); C hecha: el motor de mapeo de la importación desde Wallos (apartado 11.2) entero en `Wallos/*.cs` — los dos formatos de JSON de Wallos aplanados a una forma común, importe/ciclo/fecha/estado/tipo resueltos cada uno con su propio aviso cuando algo no se reconoce; D hecha, con ella se cierra la Fase 6 entera: `POST /api/import/wallos/preview` (sube el fichero, devuelve los candidatos con sus avisos, no guarda nada) y `POST /api/import/wallos/commit` (crea los gastos elegidos dentro de una transacción, sin sesión entre las dos llamadas — la lista completa, ya editada, viaja en el propio cuerpo), ver [Wallos.es.md](./Wallos.es.md) y [Controllers.es.md](./Controllers.es.md). Pendiente, aunque no bloquea nada: verificar el mapeo de Wallos contra un fichero real (ver [Wallos.es.md](./Wallos.es.md)). Fase 7 (apartado 11.4, modo demo) en curso, troceada en 3 mini-fases — A hecha: `Demo/DemoDataset.cs`/`DemoSeeder.cs` construyen y guardan los 14 gastos del apartado 6 (con sus cobros históricos e historial de precios para Seguro de hogar), con todas las fechas desplazadas según la diferencia entre "hoy" y el 20-nov-2026 del dataset — validado cifra por cifra contra la tabla de "resultados esperados" del apartado 6 reutilizando los calculadores reales de la Fase 2/3 (el test de aceptación más fuerte del proyecto hasta ahora), B hecha: `POST /api/demo` (solo si no hay ningún gasto, `409` si lo hay) y `DELETE /api/demo` (borra todo lo `IsDemo`, confiando en el `ON DELETE CASCADE` real del esquema) — `AppSettings` gana `EnableDemo()`/`DisableDemo()`, y `SpanishProblemDetails` gana su primera traducción de `409`; C hecha, con ella se cierra la Fase 7 entera: `IsDemoActiveAsync` (nuevo método de extensión sobre `SubscriptionManagerDbContext`) propaga `IsDemo` a todo lo que el usuario cree mientras dura la demo — `RecurringExpensesController` (crear gasto, registrar cobro), `ImportsController.Commit` y `WallosImportController.Commit` — sin ningún fichero nuevo en `Demo/`, solo esos cuatro sitios tocados, ver [Demo.es.md](./Demo.es.md), [Controllers.es.md](./Controllers.es.md) y [Persistence.es.md](./Persistence.es.md) — 2026-12-25, ver el [Roadmap](../Roadmap/Roadmap.es.md). Fase 8 (frontend) en curso, mini-fase A hecha: cimientos de React/Vite/TypeScript, cliente API tipado y enrutado; mini-fase B (pantalla Resumen) completa — B1: formateadores, curvas de easing exactas del diseño, cabecera/interruptor/contador animado reutilizables, y el total + los tres datos + "Lo que vence pronto" ya contra datos reales; B2: el gráfico "Por tipo de gasto" (donut SVG de dos anillos, paleta con rampa para más de 4 tipos, resaltado coordinado con la leyenda); B3, con ella se cierra la pantalla Resumen entera: la cartera de tarjetas (grabado por tipo, anillo de días con `cycleProgress` real, giro 3D en tres capas anidadas, inclinación por ratón, 24 iconos propios); mini-fase C hecha: la pantalla Detalle (reutiliza la tarjeta de B3, botones Editar/Dar de baja-Reactivar, panel de fecha límite, panel de historial de precio con gráfico de línea); mini-fase D (Nuevo gasto/Editar) completa — D1: el camino de creación (buscador de catálogo que dobla de campo de nombre, chips de tipo, modo de importe, frecuencia + meses activos, y la vista previa "Así se verá" reutilizando la tarjeta de B3 contra `POST /api/expenses/preview` real); D2, con ella se cierra la pantalla entera: sección Contrato (4 interruptores), avisos, y el modo Editar vía `PUT` (con `ExpenseUpdateInput`, un tipo propio que refleja los campos siempre obligatorios de `RecurringExpenseUpdateRequest.cs` — sin `AmountMode`/`AmountMin`/`AmountMax`, que ese endpoint no admite); mini-fase E hecha: la pantalla Previsión (línea de 90 días proporcional, hucha con la suma de `shouldHaveSaved`, y el aviso de nómina sin configurar del apartado 12.2); mini-fase F (Importar) completa — F1: fichero + revisar mapeo, con `ColumnMappingTable.tsx` (un desplegable por dato, no por columna cruda) y la corrección de `MappingConfidence` (solo `High`/`Low`, no tres valores); F2, con ella se cierra la pantalla entera: lista de cobros detectados editable, anuales sugeridos ("importe pendiente"), y el paso "Listo" que resuelve los `priceChangeCandidates` con un `PUT` real (`expenseToUpdateInput`, nuevo en `api/expenses.ts`); mini-fase G hecha: la pantalla Tu foto (total anual animado, barra por tipo reutilizando la paleta de B2, y el enlace de calendario de `api/calendar.ts` finalmente en uso); mini-fase H (Bienvenida, la última de las 7 pantallas) completa — H1: `Home.tsx` como puerta de entrada real en `/` (decide Bienvenida o Resumen; se quita la ruta `/welcome` suelta de la mini-fase A) y los dos caminos principales de Bienvenida (ir a Importar, o cargar la demo vía `api/demo.ts`); H2, con ella se cierran las 7 pantallas del prototipo entero: "Traer tus datos de otra herramienta" (Wallos y restaurar copia de seguridad), cerrando los dos últimos cabos sueltos de `api/wallos.ts`/`api/backup.ts` desde la mini-fase A — todo verificado con datos reales, lo destructivo (restaurar copia) contra una instancia de backend aparte y un `.db` temporal, nunca contra la base de datos de desarrollo real; mini-fase I — "lo mínimo" del apartado 12.2, sin diseño propio — I1: `components/SettingsMenu.tsx` (menú de ajustes nuevo en `Header`, con los 8 elementos del apartado — Nómina, calendario, importar extracto, exportar/restaurar copia, importar desde Wallos, salir de la demo, acerca de) y `components/DemoBanner.tsx` (la banda "Estás viendo datos de ejemplo"); `WallosImportPanel.tsx`/`BackupRestorePanel.tsx` (nacidos en H2 dentro de `routes/welcome/`) se trasladan a `components/` al aparecer este segundo uso real; I2, con ella se cierra la mini-fase I y la Fase 8 entera: en `routes/Summary.tsx`, `routes/summary/IncompleteNotice.tsx` (aviso "Tienes N gastos sin completar" con enlace de edición por gasto — primer uso real de `isIncomplete`/`missingFields` en el frontend) y `routes/summary/PausedAndCancelledSection.tsx` (sección plegable "Pausados y dados de baja (n)" con un `<details>` nativo, enlace de detalle por gasto) — ver [Frontend.es.md](./Frontend.es.md). En el backend, de la mini-fase A solo cambió `Program.cs` (política de CORS para el servidor de desarrollo de Vite, detallada más abajo); B1-H2 no tocaron nada del backend (solo corrigieron, en el propio frontend, varios tipos de `api/types.ts` que no coincidían con los enums/DTOs reales — el último, en F1, `MappingConfidence`). Si el código cambia y esto no, confía en el código: cada fase nueva trae su actualización correspondiente a esta guía.

## 🧩 Cómo funciona todo junto

Esta sección es el relato unificado: cómo interactúan **todas** las piezas a la vez, en vez de pieza por pieza. Los ficheros de detalle (más abajo) explican el "qué hace cada línea de este fichero concreto"; esta sección explica el "cómo se conecta esto con todo lo demás". Todo el SQL que aparece aquí es **real**, capturado ejecutando la app de verdad (con el logging de EF Core que ya viene activado por defecto en `appsettings.json`), no una aproximación de memoria.

> **Aviso**: los apartados A), B) y C) de abajo usan como ejemplo `Category`/`Subscription` y sus endpoints (`POST /api/Categories`, `POST /api/Subscriptions`...) — ya **no existen** (borrados en la Fase 1). Se dejan tal cual, a propósito, porque lo que enseñan de verdad (cómo encajan Kestrel, DI, EF Core y los manejadores de excepción en una petición real; la ejecución diferida de LINQ; las restricciones de la base de datos) sigue siendo exactamente igual de cierto con cualquier entidad — solo cambian los nombres. Pendiente de reescribir con un ejemplo de `RecurringExpense`/`ChargeRecord` — todavía no se ha hecho, aunque sus controllers ya existen.

### A) Una petición real, de principio a fin

**Caso 1 — crear una categoría, y luego una suscripción dentro de ella.**

Petición: `POST /api/Categories` con `{"name":"Streaming"}`.

1. Llega a Kestrel, pasa `UseHostFiltering()` (la cabecera `Host` es `127.0.0.1`, está permitida), entra en el `try` de `UseExceptionHandler()`, el enrutador hace *match* con `CategoriesController.Create`.
2. `[ApiController]` deserializa el cuerpo JSON a un `CategoryRequest { Name = "Streaming" }` — no hay ningún atributo de validación en este DTO, así que llega sin más comprobación a la acción.
3. Dentro de `Create`, la primera línea (`dbContext.Categories.AnyAsync(c => c.Name == request.Name)`) es la primera vez que se toca la base de datos en esta petición. En ese instante, EF Core traduce la expresión LINQ a SQL y la ejecuta — **no antes**. La consulta real capturada:
   ```sql
   SELECT EXISTS (
       SELECT 1
       FROM "Categories" AS "c"
       WHERE "c"."Name" = @request_Name)
   ```
   Nótese que EF Core no hizo un `SELECT *` ni trajo filas: tradujo directamente la intención ("¿existe alguna?") al `EXISTS` de SQL, que SQLite puede resolver sin ni siquiera leer una fila completa.
4. No existe ninguna → `new Category("Streaming")` (constructor del dominio, valida, asigna `CreatedAt`) → `dbContext.Categories.Add(category)` marca la entidad como `Added` en el *change tracker*, **todavía sin tocar la base de datos**.
5. `TrySaveChangesAsync()` llama a `SaveChangesAsync()`, que es quien de verdad genera y ejecuta el SQL:
   ```sql
   INSERT INTO "Categories" ("CreatedAt", "Name")
   VALUES (@p0, @p1)
   RETURNING "Id";
   ```
   El `RETURNING "Id"` es la forma en que el proveedor de SQLite de EF Core recupera, en la misma instrucción, el id autoincremental que acaba de generar SQLite — y EF Core lo escribe automáticamente en `category.Id` (la propiedad C#), sin que el código de este proyecto tenga que pedirlo aparte.
6. `CreatedAtAction(...)` construye la respuesta `201`. Cuerpo real devuelto: `{"id":1,"name":"Streaming","createdAt":"2026-11-21T06:46:31.103241Z"}`.

Ahora, `POST /api/Subscriptions` con `{"name":"Netflix","description":"","price":14.99,"billingCycle":1,"startDate":"2026-11-21","categoryId":1}`:

1. `[EnumDataType(typeof(BillingCycle))]` sobre `BillingCycle` en `SubscriptionCreateRequest` ya comprobó, **antes de que la acción se ejecute siquiera**, que `1` es un valor válido del enum (`Monthly`). Si hubiera sido `99`, la acción no se habría llegado a llamar — ASP.NET Core habría respondido `400` él solo.
2. `dbContext.Categories.FindAsync(request.CategoryId)` — primera consulta real:
   ```sql
   SELECT "c"."Id", "c"."CreatedAt", "c"."Name"
   FROM "Categories" AS "c"
   WHERE "c"."Id" = @p
   LIMIT 1
   ```
   (`FindAsync` sí mira primero el *change tracker* en memoria por si esa entidad ya estuviera cargada en esta misma petición — aquí no lo estaba, así que fue a la base de datos.)
3. Comprobación de nombre duplicado **dentro de esa categoría**:
   ```sql
   SELECT EXISTS (
       SELECT 1
       FROM "Subscriptions" AS "s"
       WHERE "s"."Name" = @request_Name AND "s"."CategoryId" = @request_CategoryId)
   ```
4. `new Subscription(...)` + `Add(...)` + `TrySaveChangesAsync()` → una única instrucción, con **las diez columnas a la vez**:
   ```sql
   INSERT INTO "Subscriptions" ("BillingCycle", "CategoryId", "CreatedAt", "Description", "EndDate", "Name", "Price", "StartDate", "Status", "UpdatedAt")
   VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9)
   RETURNING "Id";
   ```
5. Repitiendo la misma petición exacta una segunda vez, la comprobación del paso 3 esta vez devuelve `true`, y el controller responde directamente `409` con `"Ya existe una suscripción llamada 'Netflix' en esta categoría."` — **sin llegar siquiera a intentar el `INSERT`**. Este es el camino de "lo detecté yo antes de guardar". El otro camino — "lo detectó la base de datos al guardar, por una carrera de verdad entre dos peticiones simultáneas" — es el que cubre `TrySaveChangesAsync` (ver [Persistence.es.md](./Persistence.es.md)); con una sola petición de curl secuencial, como aquí, no se puede provocar ese segundo camino, pero el código que lo maneja es el mismo `if (!await dbContext.TrySaveChangesAsync())` en los dos casos.

**Caso 2 — cambiar el precio de esa suscripción** (`PUT /api/Subscriptions/1/price` con `{"newPrice":16.99}`):

1. `FindAsync(1)` sobre `Subscriptions` — trae la entidad completa (las once columnas), y esta vez **sí** queda bajo seguimiento del *change tracker* (no se usó `AsNoTracking()`), porque hace falta para el paso siguiente.
2. `subscription.ChangePrice(16.99)` — código C# puro, sin SQL todavía: crea el `PriceHistory` (con el precio viejo `14.99` y el nuevo `16.99`), y pone `subscription.Price = 16.99`. En este instante, el *change tracker* ya sabe, por comparación interna, que esa propiedad cambió.
3. `dbContext.PriceHistories.Add(priceHistory)` + un único `SaveChangesAsync()` — y aquí está lo más revelador de cómo funciona EF Core: **una sola llamada a `SaveChangesAsync()` generó dos instrucciones SQL distintas**, una por cada entidad que había cambiado, ejecutadas las dos dentro de la misma transacción implícita:
   ```sql
   INSERT INTO "PriceHistories" ("ChangedAt", "NewPrice", "OldPrice", "SubscriptionId")
   VALUES (@p0, @p1, @p2, @p3)
   RETURNING "Id";

   UPDATE "Subscriptions" SET "Price" = @p0, "UpdatedAt" = @p1
   WHERE "Id" = @p2
   RETURNING 1;
   ```
   Nótese que el `UPDATE` **solo** toca `Price` y `UpdatedAt` — las únicas dos columnas que de verdad cambiaron. EF Core no regenera la fila entera; el *change tracker* sabe exactamente qué propiedades se modificaron desde que se cargó la entidad, y genera el `UPDATE` mínimo necesario. Si la petición fallara a mitad (por ejemplo, un corte de luz entre las dos instrucciones), SQLite revierte la transacción entera — nunca quedaría el `PriceHistory` creado sin el precio actualizado, o viceversa.

**Caso 3 — consultar lo que vence pronto** (`GET /api/Subscriptions/upcoming`):

Una única consulta SQL, capturada tal cual:
```sql
SELECT "s"."Id", "s"."BillingCycle", "s"."CategoryId", "s"."CreatedAt", "s"."Description", "s"."EndDate", "s"."Name", "s"."Price", "s"."StartDate", "s"."Status", "s"."UpdatedAt"
FROM "Subscriptions" AS "s"
WHERE "s"."Status" = 0
```
Esto confirma, con evidencia real, lo que se explica en [Controllers.es.md](./Controllers.es.md#getupcomingfromquery-int-withindays--30--get-apisubscriptionsupcoming): **no hay ningún filtro de fecha en el SQL**. SQLite solo filtra por `Status = 0` (es decir, `Active`) y devuelve esas filas completas. Todo lo demás — calcular la próxima fecha de renovación de cada una, descartar las que caen fuera de la ventana pedida, ordenarlas — pasa **después**, en C#, sobre la lista ya en memoria, porque `GetNextRenewalDate()` no es traducible a SQL.

### B) Cómo funciona EF Core, como sistema completo

Con los tres casos de arriba ya vistos con SQL real, las piezas sueltas de EF Core cobran sentido como un único mecanismo:

- **El `DbContext` es, a la vez, una unidad de trabajo y un catálogo de lo que está pasando.** Vive una sola instancia por petición HTTP (registrado como `Scoped` en `Program.cs`). Dentro, mantiene el ***change tracker***: por cada entidad que se carga desde una consulta, o que se añade con `.Add(...)`, EF Core guarda una copia "tal y como estaba" y vigila la actual, asignándole un estado: `Added` (nueva, falta el `INSERT`), `Unchanged` (igual que cuando se cargó), `Modified` (alguna propiedad cambió, falta el `UPDATE`), `Deleted` (marcada con `.Remove()`, falta el `DELETE`), o `Detached` (no se está vigilando — lo que consigue `AsNoTracking()`, o una entidad que nunca pasó por el `DbContext`).
- **Las consultas LINQ no se ejecutan al escribirlas, sino al enumerarlas.** `dbContext.Categories.Where(...)` por sí solo no toca la base de datos — es una "receta" (`IQueryable`, un árbol de expresión en memoria). Solo al llamar a algo que de verdad necesita el resultado (`ToListAsync()`, `FirstOrDefaultAsync()`, `AnyAsync()`, o simplemente recorrer con `foreach`) EF Core traduce ese árbol de expresión a texto SQL y lo manda a SQLite — esto se llama **ejecución diferida**, y es por lo que, en los controllers de este proyecto, se puede ir añadiendo `.Where(...)` condicionalmente (ver `PriceHistoriesController.Get`) antes de ejecutar nada.
- **`SaveChangesAsync()` es el único punto donde se escribe de verdad.** Cuando se llama, EF Core recorre el *change tracker* completo, calcula **el conjunto mínimo** de instrucciones `INSERT`/`UPDATE`/`DELETE` necesarias (una por cada entidad `Added`/`Modified`/`Deleted`, respetando el orden correcto según las claves foráneas — p. ej. no puede insertar una `Subscription` antes de que su `Category` ya tenga un `Id` real), y las ejecuta todas dentro de **una única transacción implícita** — como se vio en el Caso 2 de arriba, con dos tablas a la vez. Si cualquiera de las instrucciones falla, ninguna de las demás queda aplicada.
- **Los valores generados por la base de datos (como el `Id` autoincremental) se devuelven y se escriben solos en el objeto C#.** El `RETURNING "Id"` visto en cada `INSERT` es la forma concreta en que esto pasa aquí: en el mismo viaje de ida y vuelta a SQLite, sin una segunda consulta aparte.
- **Las migraciones son lo que mantiene sincronizado el modelo C# con el esquema real.** Todo lo anterior — el *change tracker*, la traducción de LINQ, el `SaveChangesAsync` — asume que las tablas de la base de datos tienen exactamente las columnas que las clases de `Domain/Entities/` y las configuraciones de `Infrastructure/Persistence/Configurations/` describen. Esa sincronización la garantizan las migraciones (ver [Persistence.es.md](./Persistence.es.md#migrations)), aplicadas automáticamente al arrancar por `DatabaseMigrationService`.
- **La conexión a SQLite se abre y cierra solo, por detrás.** No hay ningún `connection.Open()` en el código de este proyecto — el `DbContext` abre la conexión la primera vez que hace falta ejecutar algo contra la base de datos, y la libera cuando el `DbContext` se destruye (al final de la petición HTTP, cuando el ámbito `Scoped` se cierra).

### C) Cómo funciona la base de datos, como sistema completo

Las tres tablas, todas sus columnas, relaciones e índices, en una sola vista — en vez de repartido migración a migración y configuración a configuración:

```mermaid
erDiagram
    CATEGORY ||--o{ SUBSCRIPTION : "RESTRICT al borrar"
    SUBSCRIPTION ||--o{ PRICE_HISTORY : "CASCADE al borrar"

    CATEGORY {
        int Id PK "autoincremental"
        string Name "único, NOCASE, max 100"
        datetime CreatedAt
    }

    SUBSCRIPTION {
        int Id PK "autoincremental"
        string Name "único junto a CategoryId, NOCASE, max 200"
        string Description "max 1000"
        decimal Price "precisión 10,2 — guardado como TEXT"
        int BillingCycle "enum: 0 Day / 1 Monthly / 2 Yearly"
        datetime StartDate
        datetime EndDate "opcional"
        datetime CreatedAt
        datetime UpdatedAt
        int Status "enum: 0 Active / 1 Paused / 2 Cancelled"
        int CategoryId FK
    }

    PRICE_HISTORY {
        int Id PK "autoincremental"
        int SubscriptionId FK
        decimal OldPrice "precisión 10,2"
        decimal NewPrice "precisión 10,2 — nunca igual a OldPrice"
        datetime ChangedAt
    }
```

Y, en una sola tabla, **todas** las restricciones reales del esquema, de dónde viene cada una en el código, y qué pasa si se viola:

| Restricción | De dónde viene (Fluent API) | Qué pasa si se viola |
|---|---|---|
| `Categories.Name` único, sin distinguir mayúsculas | `CategoryConfiguration`: `.UseCollation("NOCASE")` + `.HasIndex(...).IsUnique()` | SQLite devuelve `SQLITE_CONSTRAINT` → `DbUpdateException` → `409` (vía `DbUpdateExceptionHandler` o `TrySaveChangesAsync`, según cuándo se detecte) |
| `(Subscriptions.Name, Subscriptions.CategoryId)` único compuesto, sin distinguir mayúsculas | `SubscriptionConfiguration`: `.UseCollation("NOCASE")` en `Name` + `.HasIndex(s => new { s.Name, s.CategoryId }).IsUnique()` | Igual que arriba — `409` |
| `Subscriptions.CategoryId` → `Categories.Id`, `RESTRICT` | `SubscriptionConfiguration`: `.OnDelete(DeleteBehavior.Restrict)` | Borrar una categoría con suscripciones falla con `SQLITE_CONSTRAINT` → `409` |
| `PriceHistories.SubscriptionId` → `Subscriptions.Id`, `CASCADE` | `PriceHistoryConfiguration`: `.OnDelete(DeleteBehavior.Cascade)` | Borrar una suscripción borra automáticamente su historial — nunca falla por esto |
| `Price`/`OldPrice`/`NewPrice` con precisión `(10,2)` | `.HasPrecision(10, 2)` en las tres configuraciones | No es una restricción que la base de datos rechace — es solo cómo EF Core serializa el `decimal` a `TEXT`; un valor con más decimales se trunca al guardar |
| `Name` con longitud máxima (100/200) y `Description` (1000) | `.HasMaxLength(...)` en las configuraciones | Documental en el esquema; SQLite, a diferencia de otros motores, no corta ni rechaza un texto más largo por sí solo — es una convención del proyecto, no una barrera dura |

Todas estas restricciones viven **solo** en las clases `*Configuration.cs` (Fluent API) — las entidades de `Domain/Entities/` no saben que ninguna de ellas existe, por diseño (ver [Concepts.md § Entity Framework Core](../Concepts/Concepts.es.md#-entity-framework-core-qué-es-un-orm)).

---

## 📂 Mapa de ficheros y dónde se explica cada uno

| Carpeta/fichero | Dónde se explica |
|---|---|
| `Program.cs` | Este documento, más abajo |
| `Domain/Entities/*.cs`, `Domain/enum/*.cs` | [Domain.es.md](./Domain.es.md) |
| `DTO/*.cs` | [Dtos.es.md](./Dtos.es.md) |
| `Infrastructure/*.cs` (manejadores de excepciones, `StartupSecurity`) | [Infrastructure.es.md](./Infrastructure.es.md) |
| `Infrastructure/Persistence/**/*.cs`, `Migrations/*.cs` | [Persistence.es.md](./Persistence.es.md) |
| `Controllers/*.cs` | [Controllers.es.md](./Controllers.es.md) |
| `Calculation/*.cs` | [Calculation.es.md](./Calculation.es.md) |
| `Catalog/*.cs`, `Catalog/catalog.es.json` | [Catalog.es.md](./Catalog.es.md) |
| `Import/*.cs` | [Import.es.md](./Import.es.md) |
| `Imports/*.cs` | [Imports.es.md](./Imports.es.md) |
| `Calendar/*.cs` | [Calendar.es.md](./Calendar.es.md) |
| `Backup/*.cs` | [Backup.es.md](./Backup.es.md) |
| `Wallos/*.cs` | [Wallos.es.md](./Wallos.es.md) |
| `Demo/*.cs` | [Demo.es.md](./Demo.es.md) |
| `backend/tests/**/*.cs` | Cubierto en detalle por capacidad (no línea a línea) en la [Guía de Pruebas](../Testing/Testing.es.md); aquí solo se explica `WebApiFactory.cs`, porque es infraestructura de producción simulada, no un test en sí — ver el final de este documento. |
| `frontend/**/*` | [Frontend.es.md](./Frontend.es.md) |

---

## 🧵 `Program.cs`, línea a línea

Este es el único fichero que se ejecuta **siempre**, de arriba a abajo, al arrancar el proceso — no tiene una clase `Program` explícita ni un método `Main`: es un fichero de **top-level statements** (una característica de C# que convierte el cuerpo del fichero entero en el `Main` implícito del programa). Contenido completo, comentado tramo a tramo:

```csharp
var builder = WebApplication.CreateBuilder(args);
```
Crea el **constructor de la aplicación**. Por debajo, esto ya hace bastante: lee `appsettings.json`, luego `appsettings.{Environment}.json` (p. ej. `appsettings.Development.json`, que no está en el repo — ver `.gitignore` — y puede no existir), después las variables de entorno, y por último los argumentos de la línea de comandos (`args`) — cada fuente posterior puede sobreescribir a la anterior. También prepara ya el registro de logging por consola que se ve en la terminal al arrancar.

```csharp
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024; // 10 MB upload limit.
});
```
**Kestrel** es el servidor HTTP que trae .NET integrado (el que realmente abre el socket y entiende HTTP). `ConfigureKestrel` permite tocar sus opciones antes de que arranque. Aquí se fija el tamaño máximo de cualquier cuerpo de petición en 10 MB — si alguien manda una petición más grande, Kestrel la corta con un error antes de que llegue a ningún controller. Hoy no hay ningún endpoint que reciba ficheros, pero esto ya queda listo para el importador de extractos bancarios de la Fase 4.

```csharp
builder.Services.AddControllers();
```
`builder.Services` es el **contenedor de inyección de dependencias** (ver [Concepts.md § Inyección de dependencias](../Concepts/Concepts.es.md#-inyección-de-dependencias-quién-construye-qué) para el concepto). `AddControllers()` registra todo lo que ASP.NET Core necesita para descubrir las clases marcadas `[ApiController]`, enlazar el JSON de la petición a los parámetros de cada acción, y serializar lo que devuelvan de vuelta a JSON.

```csharp
builder.Services.AddOpenApi();
```
Registra el generador del documento OpenAPI (la descripción máquina-legible de la API — ver el endpoint `/openapi/v1.json` cuando está en desarrollo). No tiene nada que ver con inteligencia artificial, a pesar del nombre parecido a "OpenAI".

```csharp
builder.Services.AddCors(options => options.AddPolicy(FrontendDevCorsPolicy, policy =>
    policy.WithOrigins(FrontendDevOrigin).AllowAnyMethod().AllowAnyHeader()));
```
Fase 8, mini-fase A. Registra una política de CORS **con nombre** (`FrontendDevCorsPolicy`, una constante declarada justo antes de `var builder = ...`, junto con `FrontendDevOrigin = "http://localhost:5173"` — el puerto por defecto del servidor de desarrollo de Vite). `WithOrigins` la restringe a ese único origen — nada de `AllowAnyOrigin()`, que además es incompatible con credenciales/cabeceras concretas si algún día hicieran falta. Esto solo **registra** la política en el contenedor de DI; todavía no hace nada hasta que `app.UseCors(...)` la active más abajo, y solo en desarrollo (ver ahí). Nótese que esto no tiene nada que ver con el apartado 14 ("la app no hace ninguna petición de red saliente") — eso es sobre peticiones que la propia app *inicia* hacia fuera; CORS es sobre si el *navegador* deja que el frontend, servido desde otro puerto en desarrollo, reciba la respuesta de una petición que él mismo hizo hacia esta API.

```csharp
builder.Services.AddExceptionHandler<ArgumentExceptionHandler>();
builder.Services.AddExceptionHandler<DbUpdateExceptionHandler>();

builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = SpanishProblemDetails.Customize);
```
Registra los dos manejadores de excepciones (detallados en [Infrastructure.es.md](./Infrastructure.es.md)) en el orden en que se probarán cuando algo lance una excepción sin capturar. `AddProblemDetails()` activa el formato de error estándar [RFC 7807](https://www.rfc-editor.org/rfc/rfc7807) (`{ "status": ..., "title": ..., "detail": ... }`) como forma por defecto de reportar errores — incluidos los que no reclama ningún `IExceptionHandler` registrado (acaban en un `500` con este mismo formato).

`options.CustomizeProblemDetails` es un *hook* que ASP.NET Core llama justo antes de escribir **cualquier** `ProblemDetails` que él mismo genere automáticamente — no los que escriben a mano `ArgumentExceptionHandler`/`DbUpdateExceptionHandler` (esos ya hacen `WriteAsJsonAsync` directamente, sin pasar por aquí). `SpanishProblemDetails.Customize` (ver [Infrastructure.es.md](./Infrastructure.es.md)) es el método que se le pasa como delegado — cubre dos casos que de otro modo quedarían en inglés y en PascalCase: la validación automática de modelo de `[ApiController]` (p. ej. un `billingCycle` que no es ninguno de los valores del enum) y los resultados "en blanco" como `NotFound()`/`BadRequest()` sin cuerpo propio.

```csharp
builder.Services.AddSingleton(TimeProvider.System);
```
Registra `TimeProvider.System` (el reloj real del sistema) como instancia única (`Singleton` — una sola instancia compartida por toda la vida de la app, en vez de una nueva por petición). Cualquier clase que, en su constructor, pida un `TimeProvider`, recibirá esta. En los tests, se sustituye por uno falso (ver [Concepts.md § TimeProvider](../Concepts/Concepts.es.md#-timeprovider-por-qué-no-usar-datetimenow-directamente)). Lo usa `DatabaseMigrationService` (marca de tiempo de las copias de seguridad) y, desde la Fase 2 mini-fase E, `RecurringExpensesController` — tal cual predecía este mismo párrafo, es quien de verdad necesita "qué día es hoy" para calcular `nextChargeDate`, `cancellationDeadline` y compañía (ver [Controllers.es.md](./Controllers.es.md)). El resto del dominio (`CreatedAt`/`UpdatedAt`/`ChangedAt`) sigue con `DateTime.UtcNow` directo, a propósito, porque ningún test necesita controlarlos.

```csharp
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
```
Este `JsonStringEnumConverter` es lo que hace que un enum se serialice como su nombre en C# (`"status": "Active"`) en vez de como el número subyacente (`"status": 0`) — tal cual pide la especificación (apartado 7, y el ejemplo del apartado 7.1) y tal cual ya asumían los ejemplos de `Api.es.md`/el fichero `.http` desde antes de que existiera este converter (un hueco real, detectado al construir la mini-fase E: antes de este cambio, la API devolvía y aceptaba los enums como números, sin que ningún test lo hubiera notado porque los tests HTTP comparan contra el propio enum de C#, no contra el texto JSON crudo). Sin ningún `JsonNamingPolicy` como argumento — así el **valor** del enum queda en PascalCase (`"Insurance"`, no `"insurance"`), mientras que el **nombre de la propiedad** sigue en camelCase (`"kind"`) gracias al comportamiento por defecto que `AddControllers()` ya traía. `AllowIntegerValues` (el valor por defecto del converter) sigue dejando pasar un número no definido como `"kind": 999` en la deserialización — el rechazo real sigue viniendo de `[EnumDataType]`, como siempre.

```csharp
var connectionString = DatabaseConnectionStringProvider.Resolve(
    builder.Configuration.GetConnectionString("DefaultConnection"));
```
Lee la clave `ConnectionStrings:DefaultConnection` de la configuración (hoy, una cadena vacía en `appsettings.json`) y se la pasa a `DatabaseConnectionStringProvider.Resolve` (detallado en [Persistence.es.md](./Persistence.es.md)), que calcula la ruta real: si está vacía, construye `%AppData%/SubscriptionManager/data.db`; si no, usa la que haya, tal cual.

```csharp
builder.Services.AddDbContext<SubscriptionManagerDbContext>(options =>
    options.UseSqlite(connectionString));
```
Registra **cómo** construir un `SubscriptionManagerDbContext` cuando algo lo necesite — con ámbito `Scoped` por defecto (una instancia nueva por petición HTTP; es el comportamiento implícito de `AddDbContext`, no hace falta pedirlo explícitamente). `UseSqlite(connectionString)` le dice a EF Core qué proveedor de base de datos usar y con qué cadena de conexión. **Esto no abre ninguna conexión todavía** — solo queda "apuntado" para cuando se use.

```csharp
var app = builder.Build();
```
Construye la aplicación de verdad: resuelve todo el grafo de dependencias registradas y arma el contenedor final. A partir de aquí, `builder` ya no se usa — todo lo que viene usa `app`.

```csharp
StartupSecurity.EnsureLoopbackOnly(app.Urls);
```
Comprobación de seguridad, en bloque, antes de montar el pipeline: `app.Urls` es la lista de URLs en las que la app está a punto de escuchar (viene de `launchSettings.json` en desarrollo, o de la variable de entorno `ASPNETCORE_URLS` en producción). Si alguna no es `localhost`/`127.0.0.1`/`::1`, este método **lanza una excepción** — y el programa se para ahí mismo, sin llegar a escuchar nada. Detalle completo en [Infrastructure.es.md](./Infrastructure.es.md).

```csharp
app.UseHostFiltering();
app.UseExceptionHandler();
```
Las dos primeras piezas del pipeline de middleware. `UseHostFiltering()` es una pieza **integrada en ASP.NET Core** (no escrita en este proyecto) que lee la clave `AllowedHosts` de la configuración (hoy, `"localhost;127.0.0.1;[::1]"`) y devuelve `400` a cualquier petición cuya cabecera `Host` no encaje con ninguna de ellas — antes de que nada más la toque. `UseExceptionHandler()` va justo después: envuelve todo lo que viene después en un `try/catch` a nivel de middleware.

```csharp
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseCors(FrontendDevCorsPolicy);
}
```
Solo en desarrollo, expone el documento OpenAPI generado antes (`AddOpenApi()`) en la ruta `/openapi/v1.json`. En producción, esta rama ni se ejecuta — no hace falta exponer el "mapa" de la API fuera de desarrollo. `app.UseCors(FrontendDevCorsPolicy)` (Fase 8, mini-fase A) activa, también solo aquí, la política registrada arriba con `AddCors` — sin ella, cualquier `fetch` del frontend (servido por Vite en otro puerto) sería bloqueado por el navegador aunque la API respondiera perfectamente. Antes de `app.MapControllers()` a propósito: el middleware de CORS tiene que decidir las cabeceras `Access-Control-Allow-*` antes de que la petición llegue a ningún controller. Todavía no hay ninguna política para producción — no hay nada sirviendo el frontend compilado desde un origen distinto todavía.

```csharp
app.UseHttpsRedirection();
```
Middleware integrado que redirige automáticamente cualquier petición `http://` a su equivalente `https://`, si hay un puerto HTTPS configurado. En el entorno de desarrollo de este proyecto, normalmente no hay (de ahí el aviso "Failed to determine the https port for redirect" que se ve en consola) — es inofensivo, simplemente no redirige nada.

```csharp
app.MapControllers();
```
Activa el enrutamiento basado en atributos: a partir de aquí, ASP.NET Core ya sabe que tiene que buscar clases `[ApiController]` con atributos `[HttpGet]`/`[HttpPost]`/etc. y mandarles las peticiones que encajen con su ruta.

```csharp
if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<SubscriptionManagerDbContext>();
    var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();
    DatabaseMigrationService.ApplyPendingMigrations(dbContext, connectionString, timeProvider);
}
```
El paso de migración automática, **saltado durante los tests** (el entorno se marca `"Testing"` desde `WebApiFactory`, ver más abajo). Desgranado:
- `app.Services.CreateScope()` crea un **ámbito de inyección de dependencias** manual — hace falta porque `SubscriptionManagerDbContext` está registrado como `Scoped` (una instancia por petición), y aquí no hay ninguna petición HTTP en curso: hay que crear el ámbito a mano para poder pedir uno.
- `using var scope = ...` — el `using` asegura que el ámbito (y el `DbContext` que cuelga de él) se libera correctamente en cuanto termina este bloque, aunque algo lance una excepción por el medio.
- `scope.ServiceProvider.GetRequiredService<T>()` — pide al contenedor, dentro de ese ámbito, una instancia de `T` (lanza una excepción si no está registrado; de ahí "Required", a diferencia de `GetService<T>()` que devolvería `null`).
- La última línea llama a la lógica real, detallada en [Persistence.es.md](./Persistence.es.md).

```csharp
app.Run();
```
Arranca Kestrel de verdad y **bloquea** — el proceso se queda aquí, atendiendo peticiones, hasta que se para (`Ctrl+C`, o una señal del sistema operativo). Todo lo que viene antes de esta línea solo se ejecuta **una vez**, al arrancar.

---

## 🧪 `WebApiFactory.cs` (test de infraestructura, no un test en sí)

Vive en `backend/tests/SubscriptionManager.API.Tests/WebApiFactory.cs`. No es un fichero de tests — es la pieza que todos los tests de integración usan para arrancar una copia completa y aislada de la app real. Merece explicación aquí porque, para entenderlo, hay que entender `Program.cs` primero.

```csharp
public class WebApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
```
Hereda de `WebApplicationFactory<Program>` — una clase de Microsoft pensada exactamente para esto: arrancar la app real (ejecutando `Program.cs` de verdad) dentro del propio proceso de test, sin un servidor de red real por debajo (usa `TestServer`, que simula el transporte HTTP en memoria). El `Program` entre `<>` es el tipo "marcador" que apunta a qué `Program.cs` arrancar — por eso hace falta `<InternalsVisibleTo Include="SubscriptionManager.API.Tests" />` en el `.csproj` de la API, para que el proyecto de tests pueda "ver" ese tipo aunque sea top-level statements. `_connection` es una única conexión SQLite en memoria, **abierta y mantenida viva** durante todo el test — importante: una base de datos `:memory:` de SQLite solo existe mientras haya al menos una conexión abierta sobre ella; si se cerrara, se perdería todo.

```csharp
    protected override IHost CreateHost(IHostBuilder builder)
    {
        _connection.Open();

        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<SubscriptionManagerDbContext>>();
            services.AddDbContext<SubscriptionManagerDbContext>(options => options.UseSqlite(_connection));
        });

        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SubscriptionManagerDbContext>().Database.EnsureCreated();

        return host;
    }
```
`CreateHost` es el método que `WebApplicationFactory` invoca para construir la app de test, y aquí se sobreescribe para personalizarlo:
1. `_connection.Open()` — abre la conexión en memoria antes de nada, así existe durante todo lo que sigue.
2. `builder.UseEnvironment("Testing")` — fuerza el entorno a `"Testing"`, lo que hace que, dentro de `Program.cs`, `app.Environment.IsEnvironment("Testing")` sea `true` y por tanto se salte el bloque de migración automática (que, si corriera aquí, migraría la base de datos en memoria **antes** de que el paso siguiente la cree con `EnsureCreated()`, chocando entre sí).
3. `builder.ConfigureServices(...)` — esto se ejecuta como parte del arranque real de `Program.cs` (técnicamente, se inserta en el pipeline de configuración del host genérico de ASP.NET Core, de forma que se aplica justo después de que `Program.cs` registre sus propios servicios, pudiendo sobreescribirlos). `services.RemoveAll<...>()` quita el registro original de `DbContextOptions<SubscriptionManagerDbContext>` (el que apuntaba al fichero real), y `services.AddDbContext<...>(options => options.UseSqlite(_connection))` registra uno nuevo que usa la conexión en memoria de este test en su lugar — nótese que aquí se le pasa la **conexión ya abierta** (`_connection`), no una cadena de texto, justo la sobrecarga de `UseSqlite` que acepta eso.
4. `base.CreateHost(builder)` — delega en la implementación real de `WebApplicationFactory`, que ejecuta `Program.cs` entero (con las sustituciones de arriba ya en vigor) y devuelve el `IHost` construido, sin llegar a bloquear en `app.Run()` (`WebApplicationFactory` tiene su propio mecanismo interno para interceptar eso).
5. El bloque final crea un ámbito de DI manual (igual que en `Program.cs`) y llama a `Database.EnsureCreated()` — este método de EF Core mira el modelo de dominio actual y crea directamente las tablas que describe, **sin pasar por ninguna migración** (es el atajo correcto para una base de datos de usar-y-tirar como esta; en la base de datos real, en cambio, se usan migraciones de verdad — ver [Persistence.es.md](./Persistence.es.md)).

```csharp
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _connection.Dispose();
    }
}
```
Al terminar el test (o el grupo de tests que comparten esta factoría), cierra la conexión SQLite en memoria — en ese momento, esa base de datos deja de existir por completo.

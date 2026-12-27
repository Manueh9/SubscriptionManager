# 🔬 Guía de Código — Backend y Base de Datos

> Referencia exhaustiva, para programador, de **todo** el código del backend, método a método y a menudo línea a línea. Distinta de [`Concepts.md`](../Concepts/Concepts.es.md) (introducción conceptual, para quien no lee código) y de [`Architecture.md`](../Architecture/Architecture.es.md) (diagramas de alto nivel, sin entrar en el cuerpo de cada método). Aquí se explica **qué hace cada línea y por qué**. Solo backend + base de datos; el frontend (Fase 8, completa) tiene su propia guía equivalente en [Frontend.es.md](./Frontend.es.md), y cómo se unen las dos mitades en [Interaccion.es.md](./Interaccion.es.md).
>
> Estado del código documentado: **Fases 1 a 8 completas** (el proyecto está en la versión `v0.2.0`, el primer MVP con frontend de principio a fin). Fase 1: modelo, migración, CRUD de `RecurringExpensesController` en `/api/expenses`. Fase 2 (mini-fases A a H): `Calculation/` tiene todo el apartado 5, ver [Calculation.es.md](./Calculation.es.md); expuesto por cuatro controllers, ver [Controllers.es.md](./Controllers.es.md). Fase 3 (mini-fases A a C): el catálogo embebido de 33 servicios (apartado 10), sus endpoints y `catalogId` en `POST /api/expenses`, ver [Catalog.es.md](./Catalog.es.md). Fase 4 — el importador de extractos (apartado 9), la fase más grande, troceada en 8 mini-fases — mini-fases A a F hechas: lectura de `.xlsx`/`.xls`/`.csv` a una cuadrícula de celdas (apartado 9.2), parseo de fechas e importes (apartado 9.5), cabecera y asignación de columnas (apartados 9.3 y 9.4), normalización de filas a movimientos con deduplicación entre ficheros (resto del apartado 9.5), la detección de cobros recurrentes completa (apartado 9.6), y los anuales sugeridos cuando el extracto cubre menos de 13 meses (apartado 9.7), ver [Import.es.md](./Import.es.md); mini-fase G completa (G1: `FileAnalysis.cs` y la capa de sesión en `Imports/`, ver [Imports.es.md](./Imports.es.md); G2 a G5: `ImportsController` entero — `POST /api/imports`, `POST /api/imports/{id}/files`, `PUT .../mapping`, `GET .../detections` y `DELETE /api/imports/{id}`, ver [Controllers.es.md](./Controllers.es.md)); mini-fase H completa, con ella se cierra la Fase 4 entera (H1: `POST /api/imports/{id}/commit` crea gastos y cobros nuevos dentro de una transacción; H2: la misma petición fusiona con un gasto existente por `catalogId` o por nombre+tipo, salta cobros duplicados por `DedupKey` y reporta `priceChangeCandidates` sin tocar el precio; H3: acepta los `catalogId` de los anuales sugeridos marcados, creando un gasto incompleto con los valores por defecto del catálogo por cada uno, igual que un alta manual) — 2026-12-21. Fase 5 (apartado 11.3, calendario ICS) en curso, troceada en 4 mini-fases — A hecha: `Calendar/IcsFormatting.cs` escapa los caracteres significativos de RFC 5545 (`\`, `;`, `,`, saltos de línea) y pliega una línea de contenido a 75 octetos sin partir caracteres UTF-8; B hecha: `Calendar/IcsEventBuilder.cs` construye el bloque `VEVENT` de un cobro futuro o de uno de los cuatro tipos de `Calculation/UpcomingEventCalculator` (fecha límite, fin de promoción/prueba/permanencia), con su `UID` estable, fechas de día completo, `SUMMARY`/`DESCRIPTION` exactos de la spec y el `VALARM` con el disparador calculado a partir de `ReminderDaysBefore`/`ReminderHour`; C hecha: `Calendar/IcsCalendarBuilder.cs` ensambla el documento entero (cabecera fija, un `VEVENT` por cobro futuro y por evento de `UpcomingEventCalculator` dentro de una ventana de 12 meses, pie, todo plegado a 75 octetos), con un único método que sirve tanto "todos los gastos" como "un gasto solo" — `UpcomingEventCalculator` ganó un parámetro `horizon` opcional para esto, sin tocar sus llamadores anteriores (ver [Calculation.es.md](./Calculation.es.md)); D hecha, con ella se cierra la Fase 5 entera: `GET /api/calendar.ics` (`CalendarController.cs`, nuevo) y `GET /api/expenses/{id}/calendar.ics` (`RecurringExpensesController.GetCalendar`) devuelven el `.ics` con `Content-Type: text/calendar; charset=utf-8` y `Content-Disposition: attachment; filename="subscription-manager.ics"` — ver [Calendar.es.md](./Calendar.es.md) y [Controllers.es.md](./Controllers.es.md). Fase 6 (apartado 11.1/11.2, copia de seguridad y Wallos) en curso, troceada en 4 mini-fases — A hecha: `Backup/BackupDocument.cs`/`BackupBuilder.cs` arman la copia de seguridad entera (ajustes, gastos con sus cobros e historial, perfiles de importación guardados), excluyendo todo lo `IsDemo`, sin usar ningún campo calculado de la Fase 2; `GET /api/backup` la descarga como `.json` con nombre fechado; B hecha: `POST /api/backup/restore` valida `format`/`version`, copia el `.db` a `backups/` (reutilizando `DatabaseMigrationService.BackUpNow`, ahora público) tras forzar un `PRAGMA wal_checkpoint(FULL)`, y borra todo y recarga la copia dentro de una transacción — los ids nacen nuevos en la restauración, pero `PriceHistory.ChangedAt` sí se conserva exacto (su propio constructor `internal`), porque de él depende el corte de 12 meses del apartado 5.6, ver [Backup.es.md](./Backup.es.md) y [Persistence.es.md](./Persistence.es.md); C hecha: el motor de mapeo de la importación desde Wallos (apartado 11.2) entero en `Wallos/*.cs` — los dos formatos de JSON de Wallos aplanados a una forma común, importe/ciclo/fecha/estado/tipo resueltos cada uno con su propio aviso cuando algo no se reconoce; D hecha, con ella se cierra la Fase 6 entera: `POST /api/import/wallos/preview` (sube el fichero, devuelve los candidatos con sus avisos, no guarda nada) y `POST /api/import/wallos/commit` (crea los gastos elegidos dentro de una transacción, sin sesión entre las dos llamadas — la lista completa, ya editada, viaja en el propio cuerpo), ver [Wallos.es.md](./Wallos.es.md) y [Controllers.es.md](./Controllers.es.md). Pendiente, aunque no bloquea nada: verificar el mapeo de Wallos contra un fichero real (ver [Wallos.es.md](./Wallos.es.md)). Fase 7 (apartado 11.4, modo demo) en curso, troceada en 3 mini-fases — A hecha: `Demo/DemoDataset.cs`/`DemoSeeder.cs` construyen y guardan los 14 gastos del apartado 6 (con sus cobros históricos e historial de precios para Seguro de hogar), con todas las fechas desplazadas según la diferencia entre "hoy" y el 20-nov-2026 del dataset — validado cifra por cifra contra la tabla de "resultados esperados" del apartado 6 reutilizando los calculadores reales de la Fase 2/3 (el test de aceptación más fuerte del proyecto hasta ahora), B hecha: `POST /api/demo` (solo si no hay ningún gasto, `409` si lo hay) y `DELETE /api/demo` (borra todo lo `IsDemo`, confiando en el `ON DELETE CASCADE` real del esquema) — `AppSettings` gana `EnableDemo()`/`DisableDemo()`, y `SpanishProblemDetails` gana su primera traducción de `409`; C hecha, con ella se cierra la Fase 7 entera: `IsDemoActiveAsync` (nuevo método de extensión sobre `SubscriptionManagerDbContext`) propaga `IsDemo` a todo lo que el usuario cree mientras dura la demo — `RecurringExpensesController` (crear gasto, registrar cobro), `ImportsController.Commit` y `WallosImportController.Commit` — sin ningún fichero nuevo en `Demo/`, solo esos cuatro sitios tocados, ver [Demo.es.md](./Demo.es.md), [Controllers.es.md](./Controllers.es.md) y [Persistence.es.md](./Persistence.es.md) — 2026-12-25, ver el [Roadmap](../Roadmap/Roadmap.es.md). Fase 8 (frontend), completa — mini-fase A hecha: cimientos de React/Vite/TypeScript, cliente API tipado y enrutado; mini-fase B (pantalla Resumen) completa — B1: formateadores, curvas de easing exactas del diseño, cabecera/interruptor/contador animado reutilizables, y el total + los tres datos + "Lo que vence pronto" ya contra datos reales; B2: el gráfico "Por tipo de gasto" (donut SVG de dos anillos, paleta con rampa para más de 4 tipos, resaltado coordinado con la leyenda); B3, con ella se cierra la pantalla Resumen entera: la cartera de tarjetas (grabado por tipo, anillo de días con `cycleProgress` real, giro 3D en tres capas anidadas, inclinación por ratón, 24 iconos propios); mini-fase C hecha: la pantalla Detalle (reutiliza la tarjeta de B3, botones Editar/Dar de baja-Reactivar, panel de fecha límite, panel de historial de precio con gráfico de línea); mini-fase D (Nuevo gasto/Editar) completa — D1: el camino de creación (buscador de catálogo que dobla de campo de nombre, chips de tipo, modo de importe, frecuencia + meses activos, y la vista previa "Así se verá" reutilizando la tarjeta de B3 contra `POST /api/expenses/preview` real); D2, con ella se cierra la pantalla entera: sección Contrato (4 interruptores), avisos, y el modo Editar vía `PUT` (con `ExpenseUpdateInput`, un tipo propio que refleja los campos siempre obligatorios de `RecurringExpenseUpdateRequest.cs` — sin `AmountMode`/`AmountMin`/`AmountMax`, que ese endpoint no admite); mini-fase E hecha: la pantalla Previsión (línea de 90 días proporcional, hucha con la suma de `shouldHaveSaved`, y el aviso de nómina sin configurar del apartado 12.2); mini-fase F (Importar) completa — F1: fichero + revisar mapeo, con `ColumnMappingTable.tsx` (un desplegable por dato, no por columna cruda) y la corrección de `MappingConfidence` (solo `High`/`Low`, no tres valores); F2, con ella se cierra la pantalla entera: lista de cobros detectados editable, anuales sugeridos ("importe pendiente"), y el paso "Listo" que resuelve los `priceChangeCandidates` con un `PUT` real (`expenseToUpdateInput`, nuevo en `api/expenses.ts`); mini-fase G hecha: la pantalla Tu foto (total anual animado, barra por tipo reutilizando la paleta de B2, y el enlace de calendario de `api/calendar.ts` finalmente en uso); mini-fase H (Bienvenida, la última de las 7 pantallas) completa — H1: `Home.tsx` como puerta de entrada real en `/` (decide Bienvenida o Resumen; se quita la ruta `/welcome` suelta de la mini-fase A) y los dos caminos principales de Bienvenida (ir a Importar, o cargar la demo vía `api/demo.ts`); H2, con ella se cierran las 7 pantallas del prototipo entero: "Traer tus datos de otra herramienta" (Wallos y restaurar copia de seguridad), cerrando los dos últimos cabos sueltos de `api/wallos.ts`/`api/backup.ts` desde la mini-fase A — todo verificado con datos reales, lo destructivo (restaurar copia) contra una instancia de backend aparte y un `.db` temporal, nunca contra la base de datos de desarrollo real; mini-fase I — "lo mínimo" del apartado 12.2, sin diseño propio — I1: `components/SettingsMenu.tsx` (menú de ajustes nuevo en `Header`, con los 8 elementos del apartado — Nómina, calendario, importar extracto, exportar/restaurar copia, importar desde Wallos, salir de la demo, acerca de) y `components/DemoBanner.tsx` (la banda "Estás viendo datos de ejemplo"); `WallosImportPanel.tsx`/`BackupRestorePanel.tsx` (nacidos en H2 dentro de `routes/welcome/`) se trasladan a `components/` al aparecer este segundo uso real; I2, con ella se cierra la mini-fase I y la Fase 8 entera: en `routes/Summary.tsx`, `routes/summary/IncompleteNotice.tsx` (aviso "Tienes N gastos sin completar" con enlace de edición por gasto — primer uso real de `isIncomplete`/`missingFields` en el frontend) y `routes/summary/PausedAndCancelledSection.tsx` (sección plegable "Pausados y dados de baja (n)" con un `<details>` nativo, enlace de detalle por gasto) — ver [Frontend.es.md](./Frontend.es.md). En el backend, de la mini-fase A solo cambió `Program.cs` (política de CORS para el servidor de desarrollo de Vite, detallada más abajo); B1-H2 no tocaron nada del backend (solo corrigieron, en el propio frontend, varios tipos de `api/types.ts` que no coincidían con los enums/DTOs reales — el último, en F1, `MappingConfidence`). Si el código cambia y esto no, confía en el código: cada fase nueva trae su actualización correspondiente a esta guía.

## 🧩 Cómo funciona todo junto

Esta sección es el relato unificado: cómo interactúan **todas** las piezas a la vez, en vez de pieza por pieza. Los ficheros de detalle (más abajo) explican el "qué hace cada línea de este fichero concreto"; esta sección explica el "cómo se conecta esto con todo lo demás". Todo el SQL que aparece aquí es **real**, capturado ejecutando la app de verdad contra una base de datos temporal y aislada (nunca la de desarrollo), con el logging de EF Core que ya viene activado por defecto en `appsettings.json` — no una aproximación de memoria. Solo trata el backend; cómo una acción del frontend llega hasta aquí está en [Interaccion.es.md](./Interaccion.es.md).

### A) Una petición real, de principio a fin

**Caso 1 — crear un gasto recurrente, y luego registrar un cobro suyo.**

Petición: `POST /api/expenses` con `{"name":"Netflix","kind":"Subscription","intervalCount":1,"intervalUnit":"Month","anchorDate":"2026-12-18","amountMode":"Fixed","amount":14.99}`.

1. Llega a Kestrel, pasa `UseHostFiltering()` (la cabecera `Host` es `127.0.0.1`, está permitida), entra en el `try` de `UseExceptionHandler()`, el enrutador hace *match* con `RecurringExpensesController.Create`.
2. `[ApiController]` deserializa el cuerpo JSON a un `RecurringExpenseCreateRequest`. Los `[EnumDataType(...)]` sobre `Kind`/`IntervalUnit`/`AmountMode` ya comprobaron, **antes de que la acción se ejecute siquiera**, que `"Subscription"`, `"Month"` y `"Fixed"` son valores válidos de sus enums — un valor inventado como `"Mensual"` nunca habría llegado a la acción; ASP.NET Core habría respondido `400` él solo.
3. Dentro de `Create`, lo primero que toca la base de datos es la comprobación del modo demo (`IsDemoActiveAsync`, ver [Persistence.es.md](./Persistence.es.md)) — la consulta real capturada:
   ```sql
   SELECT "a"."IsDemo"
   FROM "AppSettings" AS "a"
   LIMIT 1
   ```
   Devuelve `false` aquí, así que el gasto se crea como real (`IsDemo = false`); si la demo estuviera activa, se marcaría `IsDemo = true` solo (Fase 7, ver [Demo.es.md](./Demo.es.md)).
4. `new RecurringExpense(...)` (constructor del dominio, valida, aplica el color/icono por defecto) → `dbContext.RecurringExpenses.Add(expense)` lo marca `Added` en el *change tracker*, **todavía sin tocar la base de datos**. `TrySaveChangesAsync()` genera entonces el `INSERT` real — con las 29 columnas de golpe, en el orden alfabético que el propio proveedor de SQLite eligió, no el de declaración de la clase:
   ```sql
   INSERT INTO "RecurringExpenses" ("AccentColor", "ActiveMonths", "Amount", "AmountMax", "AmountMin",
       "AmountMode", "AnchorDate", "CatalogId", "CommitmentEndDate", "CreatedAt", "Description",
       "EarlyCancellationFee", "EndDate", "Icon", "IntervalCount", "IntervalUnit", "IsDemo", "Kind",
       "Name", "NoticeAmount", "NoticeUnit", "PriceAfterPromo", "PromoEndDate", "RemindBeforeCharge",
       "RemindBeforeDeadline", "StartDate", "Status", "TrialEndDate", "UpdatedAt")
   VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p10, @p11, @p12, @p13, @p14, @p15, @p16,
       @p17, @p18, @p19, @p20, @p21, @p22, @p23, @p24, @p25, @p26, @p27, @p28)
   RETURNING "Id";
   ```
   Como en el modelo viejo, el `RETURNING "Id"` es lo que le devuelve a EF Core el id autoincremental recién generado por SQLite, en el mismo viaje — y EF Core lo escribe solo en `expense.Id`.
5. La respuesta `201` real no es un volcado directo de la fila: el controller la enriquece con los calculadores de `Calculation/` (`nextChargeDate`, `cycleProgress`, `annualCost`...) — ninguno de esos campos existe como columna; se calculan en el momento de responder, a partir de `AnchorDate`/`IntervalCount`/`IntervalUnit` y de "hoy" (ver [Calculation.es.md](./Calculation.es.md)).

**Lo que de verdad cambió frente al modelo viejo**: repitiendo la misma petición exacta una segunda vez (verificado contra el backend real), el resultado es un **segundo** gasto llamado "Netflix", con su propio id, y otro `201` — no hay ningún `409`. A diferencia de `Category`/`Subscription`, aquí **no existe ninguna comprobación de nombre duplicado**, ni como `EXISTS` antes de guardar ni como índice único en la base de datos — es una decisión real del dominio actual, documentada tal cual en el propio código: *"No unique index on Name on purpose — decided with Manuel (spec 4.3): more than one `RecurringExpense` is allowed to share the same name"* (`RecurringExpenseConfiguration.cs`). Nada impide, por ejemplo, llevar dos cuentas de Netflix a la vez.

Ahora, `POST /api/expenses/1/charges` con `{"date":"2026-12-18","amount":14.99}` (registrar el primer cobro de ese gasto):

1. Vuelve a comprobar el modo demo (la misma consulta `SELECT "a"."IsDemo"` de arriba — se repite en cada endpoint que crea algo, nunca se guarda en una variable de petición compartida).
2. `new ChargeRecord(...)` + `Add(...)` + `TrySaveChangesAsync()` → un único `INSERT`, esta vez con solo 8 columnas (todo lo que un cobro tiene):
   ```sql
   INSERT INTO "ChargeRecords" ("Amount", "BankConcept", "CreatedAt", "Date", "DedupKey", "IsDemo",
       "RecurringExpenseId", "Source")
   VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7)
   RETURNING "Id";
   ```
   `Source` queda como `"Manual"` — el mismo campo que, en un cobro traído del importador de extractos, valdría `"Imported"` en su lugar (ver [Import.es.md](./Import.es.md)); `BankConcept`/`DedupKey` quedan a `NULL` porque un cobro manual no viene de ninguna fila de un extracto bancario.

**Caso 2 — listar los gastos** (`GET /api/expenses`, sin más gastos que el Netflix de arriba):

Son, como mínimo, tres consultas, no una sola — y la forma exacta de la segunda **depende de cuántos gastos haya**:
```sql
SELECT "r"."Id", "r"."AccentColor", ... FROM "RecurringExpenses" AS "r"
WHERE "r"."Status" = @parsedStatus

SELECT "c"."Id", "c"."Amount", ... FROM "ChargeRecords" AS "c"
WHERE "c"."RecurringExpenseId" = @expenseIds1

SELECT "p"."Id", "p"."ChangedAt", ... FROM "PriceHistories" AS "p"
WHERE "p"."RecurringExpenseId" = @expenseIds1
```
La primera trae los gastos que encajan con el filtro de estado (por defecto, solo `Active`). Las otras dos cargan, en un único viaje cada una, los cobros y el historial de precio de **todos** los gastos recién traídos — nunca uno por fila (eso sería el clásico problema N+1). Con un solo gasto en la lista, EF Core simplifica la condición a `= @expenseIds1`, como arriba; repitiendo exactamente lo mismo con **dos** gastos (verificado contra el backend real, creando un segundo gasto "Spotify"), la misma consulta pasa a:
```sql
WHERE "c"."RecurringExpenseId" IN (@expenseIds1, @expenseIds2)
```
Es el mismo código C# (`dbContext.ChargeRecords.Where(charge => expenseIds.Contains(charge.RecurringExpenseId))`, `RecurringExpensesController.cs`) generando SQL distinto según los datos — la traducción de LINQ no es un texto fijo, depende de los valores reales de la consulta.

**Caso 3 — consultar el resumen** (`GET /api/summary`):

Una única consulta, y sin ningún `WHERE`:
```sql
SELECT "r"."Id", "r"."AccentColor", ... FROM "RecurringExpenses" AS "r"
```
Trae **todos** los gastos, sea cual sea su estado — a diferencia del `GET /api/expenses` de arriba. Hace falta así porque `ExpensesSummaryCalculator` (ver [Calculation.es.md](./Calculation.es.md)) necesita contar también los pausados/cancelados/incompletos para el propio resumen, no solo los activos. A partir de ahí, una segunda consulta (igual que antes) trae los cobros de todos esos gastos a la vez, y **todo lo demás** — el total anual/mensual, el desglose por tipo, los próximos 30 días — se calcula en memoria, en C#, no con ninguna consulta de agregación SQL. La razón sigue siendo la misma que con el modelo viejo: SQLite guarda los `decimal` como `TEXT` para no perder precisión (ver [Database.es.md](../Database/Database.es.md)), así que no hay forma de que SQLite sume precios él solo con un `SUM(...)` — hay que traerlos y sumarlos en C#.

### B) Cómo funciona EF Core, como sistema completo

Con los tres casos de arriba ya vistos con SQL real, las piezas sueltas de EF Core cobran sentido como un único mecanismo:

- **El `DbContext` es, a la vez, una unidad de trabajo y un catálogo de lo que está pasando.** Vive una sola instancia por petición HTTP (registrado como `Scoped` en `Program.cs`). Dentro, mantiene el ***change tracker***: por cada entidad que se carga desde una consulta, o que se añade con `.Add(...)`, EF Core guarda una copia "tal y como estaba" y vigila la actual, asignándole un estado: `Added` (nueva, falta el `INSERT`), `Unchanged` (igual que cuando se cargó), `Modified` (alguna propiedad cambió, falta el `UPDATE`), `Deleted` (marcada con `.Remove()`, falta el `DELETE`), o `Detached` (no se está vigilando — lo que consigue `AsNoTracking()`, usado en casi todas las lecturas de este proyecto porque casi nunca hace falta volver a guardar lo que se acaba de leer).
- **Las consultas LINQ no se ejecutan al escribirlas, sino al enumerarlas.** `dbContext.RecurringExpenses.Where(...)` por sí solo no toca la base de datos — es una "receta" (`IQueryable`, un árbol de expresión en memoria). Solo al llamar a algo que de verdad necesita el resultado (`ToListAsync()`, `FirstOrDefaultAsync()`, `AnyAsync()`, o simplemente recorrer con `foreach`) EF Core traduce ese árbol de expresión a texto SQL y lo manda a SQLite — esto se llama **ejecución diferida**. El Caso 2 de arriba es la prueba más clara de esto en este proyecto: el mismo `.Where(expenseIds.Contains(...))` se tradujo a `=` o a `IN (...)` según cuántos elementos tuviera `expenseIds` en el momento de enumerar la consulta, no en el momento de escribirla.
- **`SaveChangesAsync()` es el único punto donde se escribe de verdad.** Cuando se llama, EF Core recorre el *change tracker* completo, calcula **el conjunto mínimo** de instrucciones `INSERT`/`UPDATE`/`DELETE` necesarias (una por cada entidad `Added`/`Modified`/`Deleted`, respetando el orden correcto según las claves foráneas — p. ej. no puede insertar un `ChargeRecord` antes de que su `RecurringExpense` ya tenga un `Id` real), y las ejecuta todas dentro de **una única transacción implícita**. Si cualquiera de las instrucciones falla, ninguna de las demás queda aplicada — el ejemplo real de este proyecto donde eso importa de verdad es `RecurringExpense.ChangeAmount(...)`, que crea un `PriceHistory` y actualiza el `Amount` del gasto en el mismo `SaveChangesAsync()`: o se guardan los dos, o ninguno.
- **Los valores generados por la base de datos (como el `Id` autoincremental) se devuelven y se escriben solos en el objeto C#.** El `RETURNING "Id"` visto en cada `INSERT` de arriba es la forma concreta en que esto pasa aquí: en el mismo viaje de ida y vuelta a SQLite, sin una segunda consulta aparte.
- **Las migraciones son lo que mantiene sincronizado el modelo C# con el esquema real.** Todo lo anterior — el *change tracker*, la traducción de LINQ, el `SaveChangesAsync` — asume que las tablas de la base de datos tienen exactamente las columnas que las clases de `Domain/Entities/` y las configuraciones de `Infrastructure/Persistence/Configurations/` describen. Esa sincronización la garantizan las migraciones (ver [Persistence.es.md](./Persistence.es.md#migrations)), aplicadas automáticamente al arrancar por `DatabaseMigrationService`.
- **La conexión a SQLite se abre y cierra sola, por detrás.** No hay ningún `connection.Open()` en el código de este proyecto — el `DbContext` abre la conexión la primera vez que hace falta ejecutar algo contra la base de datos, y la libera cuando el `DbContext` se destruye (al final de la petición HTTP, cuando el ámbito `Scoped` se cierra).

### C) Cómo funciona la base de datos, como sistema completo

Las cinco tablas reales de hoy, todas sus columnas, relaciones e índices, en una sola vista — en vez de repartido migración a migración y configuración a configuración:

```mermaid
erDiagram
    RECURRING_EXPENSE ||--o{ CHARGE_RECORD : "CASCADE al borrar"
    RECURRING_EXPENSE ||--o{ PRICE_HISTORY : "CASCADE al borrar"

    RECURRING_EXPENSE {
        int Id PK "autoincremental"
        string Name "max 100 — SIN índice único, a propósito (spec 4.3)"
        string Description "max 500"
        string Kind "enum como texto: Subscription/Insurance/Tax/Other..."
        string Status "enum como texto: Active/Paused/Cancelled"
        int IntervalCount
        string IntervalUnit "enum: Day/Week/Month/Year"
        date AnchorDate "nullable"
        int ActiveMonths "nullable — máscara de 12 bits, 'solo en algunos meses'"
        date StartDate "nullable"
        date EndDate "nullable"
        string AmountMode "enum: Fixed/Variable/Approximate"
        decimal Amount "nullable, precisión 10,2 — guardado como TEXT"
        decimal AmountMin "nullable, precisión 10,2"
        decimal AmountMax "nullable, precisión 10,2"
        date CommitmentEndDate "nullable — permanencia"
        decimal EarlyCancellationFee "nullable, precisión 10,2"
        date PromoEndDate "nullable"
        decimal PriceAfterPromo "nullable, precisión 10,2"
        date TrialEndDate "nullable"
        int NoticeAmount "nullable — preaviso"
        string NoticeUnit "enum nullable: Day/Month"
        bool RemindBeforeCharge
        bool RemindBeforeDeadline
        string AccentColor "max 7, ej. #FFA03C"
        string Icon "max 20"
        string CatalogId "nullable, max 50 — SIN índice único tampoco"
        bool IsDemo
        datetime CreatedAt "UTC"
        datetime UpdatedAt "UTC"
    }

    CHARGE_RECORD {
        int Id PK "autoincremental"
        int RecurringExpenseId FK
        decimal Amount "precisión 10,2"
        string BankConcept "nullable, max 200 — solo si viene de un extracto"
        string DedupKey "nullable, max 64 — único junto a RecurringExpenseId"
        string Source "enum como texto: Manual/Imported"
        bool IsDemo
        datetime CreatedAt "UTC"
    }

    PRICE_HISTORY {
        int Id PK "autoincremental"
        int RecurringExpenseId FK
        decimal OldPrice "precisión 10,2"
        decimal NewPrice "precisión 10,2"
        datetime ChangedAt "UTC — se puede fijar a mano al restaurar una copia"
    }

    IMPORT_PROFILE {
        int Id PK "autoincremental"
        string HeaderSignature "único, max 64 — identifica 'esta forma de extracto ya la vi'"
    }

    APP_SETTINGS {
        int Id PK "fila única — siempre Id=1"
        int PaydayDay "nullable"
        int PaymentsPerYear "12 o 14"
        bool IsDemo "el interruptor global del modo demo"
    }
```

`ImportProfile` y `AppSettings` no tienen ninguna relación con las demás tablas — `ImportProfile` solo recuerda, por su `HeaderSignature`, el mapeo de columnas que se usó la última vez para una forma de extracto ya vista (ver [Import.es.md](./Import.es.md)); `AppSettings` es, a propósito, una tabla de una única fila con los ajustes globales de toda la app (nómina, modo demo), no algo con una fila por usuario — este proyecto solo tiene uno.

Y, en una sola tabla, **todas** las restricciones reales del esquema, de dónde viene cada una en el código, y qué pasa si se viola:

| Restricción | De dónde viene (Fluent API) | Qué pasa si se viola |
|---|---|---|
| `RecurringExpenses.Name` **sin** índice único, a propósito | `RecurringExpenseConfiguration`: solo `.HasMaxLength(100)`, ningún `.HasIndex(...)` sobre `Name` | Nada — dos gastos pueden llamarse igual, verificado contra el backend real |
| `(ChargeRecords.RecurringExpenseId, ChargeRecords.DedupKey)` único compuesto | `ChargeRecordConfiguration`: `.HasIndex(c => new { c.RecurringExpenseId, c.DedupKey }).IsUnique()` | Reimportar la misma fila de un extracto para el mismo gasto falla con `SQLITE_CONSTRAINT` → `409` (vía `DbUpdateExceptionHandler`). SQLite trata cada `NULL` como distinto en un índice único, así que los cobros manuales (`DedupKey` siempre `NULL`) nunca chocan entre sí por esto |
| `ChargeRecords.RecurringExpenseId` → `RecurringExpenses.Id`, `CASCADE` | `ChargeRecordConfiguration`: `.OnDelete(DeleteBehavior.Cascade)` | Borrar un gasto borra automáticamente sus cobros — nunca falla por esto |
| `PriceHistories.RecurringExpenseId` → `RecurringExpenses.Id`, `CASCADE` | `PriceHistoryConfiguration`: `.OnDelete(DeleteBehavior.Cascade)` | Igual que arriba, con el historial de precio |
| `ImportProfiles.HeaderSignature` único | `ImportProfileConfiguration`: `.HasIndex(p => p.HeaderSignature).IsUnique()` | `SQLITE_CONSTRAINT` → `409` si algo intentara guardar dos perfiles con la misma firma |
| Todos los `decimal` (`Amount`, `OldPrice`, `NewPrice`...) con precisión `(10,2)` | `.HasPrecision(10, 2)` en cada configuración que tiene un `decimal` | No es una restricción que la base de datos rechace — es solo cómo EF Core serializa el `decimal` a `TEXT`; un valor con más decimales se trunca al guardar |
| Longitudes máximas (`Name` 100, `Description` 500, `BankConcept` 200...) | `.HasMaxLength(...)` en las configuraciones | Documental en el esquema; SQLite, a diferencia de otros motores, no corta ni rechaza un texto más largo por sí solo — es una convención del proyecto, no una barrera dura |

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
| (ninguna carpeta propia — es el puente entre las dos de arriba) | [Interaccion.es.md](./Interaccion.es.md) |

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

# 🧪 Guía de Pruebas Manuales de la API

[🇬🇧 English](./Testing.en.md) | 🇪🇸 **Español**

> Cómo probar a mano los endpoints descritos en la [Referencia de la API](../Api/Api.es.md), ya sea con el fichero `.http` incluido o con una herramienta como Bruno/Postman/Insomnia.

---

## 📋 Índice

1. [Arrancar la API](#-arrancar-la-api)
2. [Opción A — El fichero `.http`](#-opción-a--el-fichero-http)
3. [Opción B — Bruno / Postman / Insomnia](#-opción-b--bruno--postman--insomnia)
4. [Opción C — Tests automatizados](#-opción-c--tests-automatizados)
5. [Secuencia de pruebas sugerida](#-secuencia-de-pruebas-sugerida)

---

## ▶️ Arrancar la API

Desde `backend/src/SubscriptionManager.API`:

```
dotnet run
```

La consola imprime la URL en la que está escuchando, p. ej. `http://localhost:5166`. Deja esta terminal abierta — el servidor sigue corriendo hasta que lo paras (`Ctrl+C`). Todas las peticiones de abajo asumen esta URL base.

---

## 📄 Opción A — El fichero `.http`

El proyecto tiene `backend/src/SubscriptionManager.API/SubscriptionManager.API.http`, con peticiones ya montadas para `RecurringExpenses` (`/api/expenses`): crear, listar, detalle, actualizar (incluido un cambio de precio que genera `PriceHistory`), cambiar estado, registrar y borrar un cobro manual, y los casos `400`/`404` documentados.

1. Ábrelo en **Rider** o **VS Code** (con la extensión *REST Client*).
2. Pulsa "Send Request" (o la ▶️ que aparece encima de cada bloque) en cada petición separada por `###`, de arriba a abajo.
3. Las peticiones que crean algo tienen nombre (`# @name createExpense`, `# @name registerCharge`), y las de abajo reutilizan automáticamente el `id` que devuelven (p. ej. `{{createExpense.response.body.$.id}}`) — así que ejecutando el fichero en orden se encadenan crear → leer → actualizar → cambiar estado → registrar/borrar un cobro → borrar, sin copiar ningún id a mano.

No hay todavía un segundo fichero de casos límite exhaustivos (como el `UpcomingRenewals.http` que tenía el modelo viejo) — no hay ningún cálculo de fechas propio que probar hasta la Fase 2.

---

## 📮 Opción B — Bruno / Postman / Insomnia

Todavía no hay una colección exportada, así que las peticiones se montan a mano:

1. Crea una petición nueva.
2. Pon el método (`GET`/`POST`/`PUT`/`DELETE`) y la URL, p. ej. `http://localhost:5166/api/expenses`.
3. Para `POST`/`PUT`, añade una cabecera `Content-Type: application/json` y pega el cuerpo JSON (ver ejemplos en la [Referencia de la API](../Api/Api.es.md)).
4. Envía, y comprueba el código de estado contra lo documentado ahí.

Ejemplo — crear un gasto:
```
POST http://localhost:5166/api/expenses
Content-Type: application/json

{ "name": "Netflix", "kind": "Subscription", "amount": 15.99 }
```

---

## 🤖 Opción C — Tests automatizados

`backend/tests/SubscriptionManager.API.Tests` es un proyecto xUnit que ejercita los mismos endpoints a través de `WebApplicationFactory`, contra una base de datos SQLite en memoria aislada (no hace falta arrancar el servidor a mano). Desde `backend/tests/SubscriptionManager.API.Tests`:

```
dotnet test
```

`RecurringExpensesEndpointsTests` cubre el camino feliz y los casos límite `400`/`404` de `/api/expenses` documentados en la [Referencia de la API](../Api/Api.es.md): crear (con y sin `anchorDate`, marcando `isIncomplete`), listar con el filtro de `status` (incluido un valor no reconocido → `400`), leer el detalle, actualizar (sin tocar el importe, cambiándolo en un gasto `Fixed` → genera `PriceHistory`, completando el importe de un gasto incompleto → no genera `PriceHistory`), cambiar de estado (incluido el rechazo por no-op), registrar y borrar un cobro manual, y borrar el gasto entero. Desde la Fase 2 mini-fase E, también cubre los campos calculados del apartado 7.1: que un gasto activo y completo los lleva todos (`nextChargeDate`, `chargesPerYear`, `annualCost`...), que uno incompleto los lleva en `0` en vez de `null` (salvo el "anillo", que sí va `null`), que un preaviso genera `cancellationDeadline` y su correspondiente `upcomingEvents`, que `GET /api/expenses` ordena por `nextChargeDate` con los incompletos al final, que `totalPaid`/`priceHistorySeries` reflejan los cobros reales, y que `POST /api/expenses/preview` devuelve los campos calculados sin que el gasto llegue a aparecer en ningún listado posterior. Estas pruebas usan `WebApiFactory.Today` (ver más abajo) en vez de fechas relativas al reloj real, para que los cálculos sean reproducibles. Desde la Fase 3 mini-fase C, también cubre `catalogId` (apartado 10.4): que `seguro-hogar` rellena nombre, tipo, intervalo, preaviso, color e icono cuando la petición no los trae; que un campo que sí viene en la petición (`kind`, `intervalUnit`) nunca lo pisa el catálogo, aunque haya uno; que un `catalogId` que no existe no rechaza la petición; que sin `catalogId` y sin `name` sigue dando `400`; y que `POST /api/expenses/preview` aplica los mismos valores por defecto.

Algunos ficheros de test se saltan HTTP por completo, porque lo que cubren se testea mejor como entrada/salida simple sobre una pieza de lógica aislada que dando toda la vuelta:

- `RecurringExpenseTests` cubre el constructor de la entidad: los valores por defecto (color/icono según `Kind`, `RemindBeforeCharge` calculado a partir de los cobros al año), cuándo un gasto cuenta como incompleto (`IsIncomplete`/`MissingFields`), cada regla de validación (rango de `IntervalCount`, `ActiveMonths` con unidad anual, `AmountMax < AmountMin`, preaviso sin su pareja, color/icono inválidos...), y sus tres métodos de comportamiento (`ChangeStatus`, `ChangeAmount` —con su `PriceHistory`, incluido el caso de completar un importe incompleto sin generar historial— y `UpdateDetails`, confirmando que este último deja intacta la familia de campos de importe y el `Status`).
- `ChargeCycleCalculatorTests` (Fase 2, mini-fase A) cubre el motor de cálculo de fechas de cobro (apartado 5.1): que un gasto `Paused`/`Cancelled`/incompleto no tiene cobros previstos (`null`), el ejemplo exacto de la especificación de un cobro mensual que empieza el día 31 (28 de febrero, 31 de marzo, 30 de abril, sin arrastrar el recorte), un cobro anual que empieza el 29 de febrero (recorta a 28 en años no bisiestos, vuelve al 29 en el siguiente bisiesto), intervalos de varios días/semanas, el filtro de `ActiveMonths` con el ejemplo del IBI de la especificación, y el suelo de `0,04` en `cycleProgress` justo después de un cobro.
- `EstimatedChargeCalculatorTests` (Fase 2, mini-fase B) cubre el importe estimado de un cobro (apartado 5.2): `Fixed` usa `Amount`, `Approximate` la media de `AmountMin`/`AmountMax`, `Variable` la media de los 3 cobros más recientes (o de los que haya, o `Amount` si no hay ninguno), el `PriceAfterPromo` antes/después de `PromoEndDate`, y que `isEstimate` depende solo del modo, incluso cuando se aplica el precio tras la promoción.
- `ExpenseCostCalculatorTests` (Fase 2, mini-fase B) cubre el coste anual/mensual (apartado 5.3): las tres exclusiones que cuentan 0 (no activo, incompleto, en prueba — con la comparación estricta `TrialEndDate > hoy`), y los dos ejemplos numéricos exactos de la especificación (extraescolares de septiembre a junio, IBI en dos plazos con meses activos).
- `RecurringExpenseOccurrencesTests` (Fase 2, mini-fase C; ampliado en la mini-fase H) cubre la serie completa de cobros (apartado 5.1, la parte que la mini-fase A no necesitó): vacía para un gasto `Paused`/incompleto, que `FutureOccurrences` empieza justo en la fecha pedida (inclusive), el filtro de `ActiveMonths` con el ejemplo del IBI, que se salta los cobros anteriores a `StartDate`, que se corta de golpe en cuanto se pasa de `EndDate`, y que el cobro que cae justo en `TrialEndDate` sí se incluye. Desde la mini-fase H, también cubre `PreviousOccurrence` (apartado 5.9): `null` si está `Paused`, el último cobro ≤ hoy, que es inclusive cuando hoy mismo es una fecha de cobro, `null` si `StartDate` todavía no ha llegado, que respeta `EndDate` también caminando hacia atrás (el caso que de verdad justificó extraer el filtro compartido), y el mismo filtro de `ActiveMonths` que `FutureOccurrences`.
- `CancellationDeadlineCalculatorTests` (Fase 2, mini-fase C) cubre la fecha límite de baja (apartado 5.4): `null` sin preaviso o con el gasto pausado, y los dos ejemplos exactos de la especificación (seguro anual con preaviso de 1 mes: visto desde el 20 de noviembre da el límite del 15 de diciembre para la renovación de enero; visto desde el 20 de diciembre, con ese límite ya pasado, salta a la renovación del año siguiente), además de las unidades de preaviso en días y semanas.
- `UpcomingEventCalculatorTests` (Fase 2, mini-fase C) cubre los eventos próximos (apartado 5.5): lista vacía sin nada que mostrar, cada uno de los cuatro tipos por separado (`CancellationDeadline`, `PromoEnd` con el importe antes/después de la promo, `TrialEnd` con el importe del primer cobro tras la prueba, `CommitmentEnd` con la penalización), que un evento fuera de la ventana de 90 días no aparece, y que varios eventos del mismo gasto salen ordenados por fecha.
- `ExpensePriceInfoCalculatorTests` (Fase 2, mini-fase D) cubre la subida de precio y el total pagado (apartado 5.6): el ejemplo exacto del seguro de hogar de la especificación (242,80€→286,00€, +8,99 %, total pagado 1.039,20€), que importes iguales en los dos cobros no generan subida (sin caer al `PriceHistory`), el respaldo a `PriceHistory` cuando no hay dos cobros con al menos 11 meses de diferencia, que un cambio de `PriceHistory` de hace más de 12 meses se ignora, que no hay nada que mostrar sin cobros ni historial, que `totalPaid`/la serie del gráfico se calculan siempre (no solo en modo `Fixed`) aunque `priceChange` no, y que la serie del gráfico sale de los cobros reales cuando existen y del `PriceHistory` en su defecto.
- `ExpensesSummaryCalculatorTests` (Fase 2, mini-fase G) cubre el resumen del panel (apartado 5.7): que los totales anuales/mensuales solo suman los gastos activos, completos y sin prueba en curso; que cada gasto cae en exactamente una de las cuatro categorías (activo, incompleto, en prueba, inactivo); que un gasto cuya prueba termina justo hoy ya cuenta como activo, no como "en prueba" (la misma comparación estricta del apartado 5.3); que `next30Days` incluye los cobros dentro de la ventana de 30 días **inclusive** en ambos extremos, y que sí cuenta el primer cobro tras una prueba aunque el gasto siga en prueba hoy mismo; que la hucha (`monthlyToSetAside`) solo suma los gastos con `chargesPerYear ≤ 6`; que `byKind` agrupa y ordena de mayor a menor en los dos niveles (tipos, y gastos dentro de cada tipo); y que `upcomingEvents` junta los eventos de varios gastos y los reordena por fecha y por nombre. Todos los gastos de estos tests son de importe `Fixed` a propósito, para no necesitar `ChargeRecord` reales — un `RecurringExpense` construido fuera de EF Core siempre tiene `Id == 0`, así que varios gastos con cobros de verdad en la misma lista chocarían por esa clave.
- `ApiRoundingTests` cubre `ApiRounding` (Fase 2, mini-fase G): que `Round2` redondea a 2 decimales con `MidpointRounding.AwayFromZero` (incluido un punto medio negativo), y que `Round(UpcomingEvent)` redondea los cuatro importes propios del evento sin tocar los que son `null`. Esto cubre, de paso, un hueco real que se había colado en la mini-fase E: `UpcomingEvent.CurrentChargeAmount`/`PriceAfterPromo`/`FirstChargeAfterTrialAmount`/`EarlyCancellationFee` se devolvían sin redondear, porque el registro se incrustaba entero en la respuesta en vez de desempaquetarse campo a campo.
- `ForecastCalculatorTests` (Fase 2, mini-fase H) cubre la previsión, la nómina y la hucha (apartados 5.8, 5.9): que `charges` respeta la ventana `[hoy, hoy+days]` inclusive en ambos extremos y excluye los gastos `Paused`; que `months` recorta correctamente los meses parciales a los bordes de la ventana; que `isMostExpensive` marca el mes de mayor total y, en un empate, el primero cronológicamente; que la nómina es `null` entera sin `PaydayDay`; que la fecha de pago se recorta al último día del mes cuando `PaydayDay` lo supera (p. ej. 31 en febrero); que marca correctamente los meses de paga extra; que la "próxima nómina" salta al mes siguiente cuando hoy mismo es día de pago; que `beforeNextPayday`/`betweenPaydays` se calculan aunque caigan fuera de la ventana pedida por `days`; que la hucha solo incluye gastos con `chargesPerYear ≤ 6`; el ejemplo numérico exacto de la fórmula de `shouldHaveSaved` (bimestral, importe 100€, a medio camino entre dos cobros: 100 × 31/61); que `shouldHaveSaved` es `0` sin cobro previo; y que un gasto sin ningún cobro futuro no aparece en la hucha. Igual que `ExpensesSummaryCalculatorTests`, todos los gastos son de importe `Fixed` para no necesitar `ChargeRecord` reales.
- `ForecastEndpointsTests` (Fase 2, mini-fase H) cubre `GET /api/forecast` a nivel HTTP: una previsión vacía sin gastos, `400` con `days` fuera de 1-365, que un gasto creado aparece en `charges`, y que la nómina se calcula en cuanto `PUT /api/settings` fija un `paydayDay`. Por el mismo motivo que `SummaryEndpointsTests`/`SettingsEndpointsTests`, tampoco comparte `WebApiFactory` entre tests.
- `CatalogServiceTests` (Fase 3, mini-fase A; ampliado en la mini-fase B) carga el recurso embebido real (no uno de prueba) y comprueba: que tiene los 33 elementos y los 2 `kindHints` del apartado 10.2, que los 33 `id` son únicos, varios casos concretos (los valores por defecto de `netflix`, que `amazon-prime` sale `verified: false` y con `suggestIfMissing`, el preaviso de `seguro-hogar`, la máscara de meses de `colegio`, que `apple` es `AmountMode.Variable` por los cargos agrupados, el preaviso del `kindHint` de seguros), y —el test que de verdad importa— uno parametrizado (`[Theory]`/`TheoryData<string>`) que construye un `RecurringExpense` real con los valores por defecto de **cada uno** de los 33 elementos, para detectar ya mismo si algún dato del catálogo violara una regla de validación del dominio (un icono no reconocido, un color mal escrito...) — en vez de descubrirlo más adelante, como un `400` inexplicable para quien solo eligió un elemento del catálogo (mini-fase C). Desde la mini-fase B, también cubre `Search`/`FindById` (apartado 7.3): que sin `q` (o con uno en blanco) devuelve los 33, que busca por nombre ignorando mayúsculas y tildes (`circulacion` encuentra "Impuesto de circulación"), que busca por alias y que respeta el límite de 10 — estas dos últimas con un `CatalogDocument` fabricado a mano (vía el constructor `internal` de `CatalogService`), porque el catálogo real no tiene ningún alias relleno — y que `FindById` no distingue mayúsculas y da `null` si no existe.
- `CatalogEndpointsTests` (Fase 3, mini-fase B) cubre `GET /api/catalog`/`GET /api/catalog/{id}` a nivel HTTP: que sin `q` devuelve los 33, que con `q=netflix` filtra a uno solo, el detalle de un elemento por `id`, y `404` con un `id` que no existe.
- `SpreadsheetReaderTests` (Fase 4, mini-fase A) cubre la lectura de ficheros a una cuadrícula (apartado 9.2): la detección de formato por contenido (firma `PK` → `.xlsx`, firma OLE → `.xls`, cualquier otra cosa → CSV), la detección de separador de CSV (`;`, `,`, tabulador, `|`, incluido que ignora los que caen dentro de un campo entrecomillado, y que no elige un candidato que nunca llega a separar nada), la detección de codificación (BOM UTF-8 reconocido, y el salto a Windows-1252 cuando el contenido no es UTF-8 válido), los dos límites del apartado 9.2 (`400` por tamaño y por número de filas), y dos pruebas de extremo a extremo: un CSV real (con su codificación detectada) y un `.xlsx` real generado con **ClosedXML** (dependencia solo de test) con dos hojas, comprobando que una celda de fecha y una numérica llegan con su valor tipado (`Cell.Date`/`Cell.Number`), no solo como texto. No hay ningún test que lea un `.xls` real completo — no hay ninguna librería ya instalada que sepa *escribir* ese formato antiguo para fabricar uno de prueba; solo la detección de su firma está cubierta directamente.
- `DateParsingTests` (Fase 4, mini-fase B) cubre el parseo de fechas (apartado 9.5): los seis formatos de texto listados (incluido que `dd/MM/yy` solo es válido con barra, nunca con guion o punto), que la hora se ignora, la cascada completa de `TryParseDate` (celda ya tipada → número de serie de Excel, con `TryParseExcelSerialDate` probado con una ida y vuelta real contra `DateTime.ToOADate`, no con un número inventado → texto), y los tres casos de `DetermineDayMonthOrder` (primer número > 12, segundo número > 12, ninguno de los dos → por defecto día primero), incluida la comprobación de que un valor en formato ISO no cuenta como pista.
- `AmountParsingTests` (Fase 4, mini-fase B) cubre el parseo de importes (apartado 9.5) reproduciendo literalmente los siete ejemplos que trae la propia especificación ("1.234,56", "-58,40", "58,40-", "1,234.56", "58.40 €", "EUR 58,40", "(58,40)"), que una celda ya numérica se redondea a 2 decimales sin pasar por el parseo de texto, y las tres reglas de `DetermineDecimalSeparator` convertidas en un sistema de votos — incluido el caso en el que un valor con un punto seguido de exactamente 3 dígitos no cuenta como prueba de que el punto es el decimal.
- `ChargeRecordTests` cubre el constructor de `ChargeRecord`: que toma el id del `RecurringExpense` que se le pasa, que `BankConcept`/`DedupKey` se guardan cuando se dan, y los tres rechazos (`Amount` no positivo, `BankConcept`/`DedupKey` demasiado largos). Al ser inmutable, no hay ningún método de actualización que testear.
- `ImportProfileTests` cubre `ImportProfile`: que `LastUsedAt` nace igual a `CreatedAt` y que `MarkUsed()` solo mueve el primero, que acepta `AmountColumn` o el par `DebitColumn`/`CreditColumn` pero rechaza las demás combinaciones (ninguno, solo uno de cargo/abono, o los dos sistemas a la vez), que la firma de cabecera tiene que ser un hash SHA-256 válido, y que `DateFormat`/`DecimalSeparator` solo aceptan los valores que el importador sabe reconocer de verdad.
- `AppSettingsTests` cubre `AppSettings`: los valores por defecto (incluida la máscara de pagas extra de junio y diciembre), que `UpdateSettings` cambia los ajustes pero nunca `IsDemo`, y las reglas de rango (`PaydayDay`, `PaymentsPerYear` solo 12 o 14, pagas extra con exactamente 2 meses cuando son 14, `ReminderDaysBefore`, `ReminderHour`).
- `DbUpdateExceptionHandlerTests` llama directamente al manejador con un `DbUpdateException` construido a propósito, confirmando que reclama una violación real de `SQLITE_CONSTRAINT` (`409`) pero deja sin capturar un error transitorio como una base de datos bloqueada (así que sigue dando `500`).
- `TrySaveChangesTests` ejercita el helper de guardado compartido de los controllers contra una base de datos SQLite en memoria real (sin HTTP), usando `ImportProfile.HeaderSignature` (su único índice único hoy) para confirmar que SQLite informa de verdad un duplicado como violación de restricción — la premisa en la que se apoya el helper.
- `DatabaseMigrationServiceTests` deja una base de datos real (en una carpeta temporal) congelada en la primera migración, para confirmar que arrancar con una migración pendiente hace copia de seguridad antes de migrar y conserva solo las 10 copias más recientes; y que si no hay ninguna migración pendiente, no toca nada. De paso (sin que sea su propósito original), es el único test que llama a `Database.Migrate()` de verdad — por eso fue el que detectó, durante la Fase 1, que añadir las `Configuration` nuevas sin una migración que las reflejara hacía que EF Core rechazara arrancar (`PendingModelChangesWarning`); los tests HTTP no se enteraron, porque usan `EnsureCreated()` en vez de migraciones (ver `WebApiFactory.cs`). Usa `FixedTimeProvider` (ver más abajo) para la marca de tiempo de las copias de seguridad.
- `ConvertToRecurringExpenseMigrationTests` prueba la migración real de la Fase 1 (`Migrations/20261216032503_ConvertToRecurringExpense.cs`) — la que de verdad convierte los datos, no la que EF Core habría generado solo (que borraría todo). Deja una base de datos en la última migración anterior a la Fase 1, inserta filas con SQL crudo (no hay ya ninguna clase `Category`/`Subscription` en C# con la que construirlas), migra a la última, y comprueba el resultado: el `BillingCycle`/`Status` antiguos convertidos a los enums nuevos, `AnchorDate`/`StartDate` recortados a solo fecha, el nombre de la categoría añadido a `Description`, los valores por defecto de color/icono/`RemindBeforeCharge`, la fila semilla de `AppSettings`, y que `PriceHistory` sigue enlazada al gasto correcto. Este test fue el que detectó, en la práctica y no solo sobre el papel, el problema real del `DROP TABLE "Categories"` explicado en [Persistence.es.md](../CodeGuide/Persistence.es.md) — sin datos sembrados de verdad, nunca habría saltado.
- `StartupSecurityTests` llama directamente a `StartupSecurity.EnsureLoopbackOnly` con distintas URLs, confirmando que acepta `localhost`/`127.0.0.1`/`::1` y rechaza cualquier otra cosa (`0.0.0.0`, una IP de red, `*`, `+`).
- `SpanishProblemDetailsTests` llama directamente a `SpanishProblemDetails.Customize` con un `ProblemDetailsContext` construido a mano, confirmando que traduce el `Title` según el código de estado y que convierte las claves de un `ValidationProblemDetails.Errors` a camelCase — sin necesitar un servidor real.
- `UtcDateTimeConvertersTests` llama directamente a `ConvertFromProvider` de los dos *value converters*, confirmando que una fecha con `Kind=Unspecified` (como la que devuelve EF Core al leer de SQLite) sale siempre con `Kind=Utc`.

`HostFilteringTests` sí es a nivel HTTP a propósito: comprueba que una petición de verdad con `Host: evil.example` recibe `400` antes de llegar a ningún controller, y que una con `Host: localhost` sigue funcionando con normalidad (contra `GET /api/expenses`, que ya responde `200` de verdad).

`SettingsEndpointsTests` (Fase 2, mini-fase F) cubre `GET`/`PUT /api/settings`: que la primera lectura crea la fila con los valores por defecto (ejercitando de paso `GetOrCreateSettingsAsync`, ya que `WebApiFactory` nunca llega a sembrarla por migración), que `PUT` actualiza y devuelve los ajustes, que las reglas del apartado 4.7 rechazan con `400` (`paymentsPerYear` distinto de 12/14, 14 pagas sin exactamente 2 meses marcados), y que `PUT` nunca toca `IsDemo`. A diferencia de todas las demás clases de test HTTP, **no** usa `IClassFixture<WebApiFactory>` compartido — crea una `WebApiFactory` nueva en el constructor y la libera en `Dispose()`, una por cada test. `AppSettings` es una fila única sin ningún nombre/id propio con el que aislar un test de otro (a diferencia de `RecurringExpense`, donde cada test crea el suyo con un nombre único) — compartir una sola base de datos entre todos estos tests habría hecho que "los valores por defecto en la primera lectura" dependiera de qué test se hubiera ejecutado antes y ya hubiera cambiado esa misma fila.

`SummaryEndpointsTests` (Fase 2, mini-fase G) cubre `GET /api/summary` a nivel HTTP: que una base de datos vacía da un resumen vacío, que un gasto recién creado y completo aparece en los totales y en `byKind`, y que uno incompleto cuenta aparte (`incompleteCount`), sin sumar a `annualTotal`. Por el mismo motivo que `SettingsEndpointsTests` — el resumen agrega **todos** los gastos de la base de datos, así que compartir una con otros tests haría que el resultado dependiera de qué más se hubiera creado antes — tampoco usa `IClassFixture<WebApiFactory>` compartido.

`FixedTimeProvider` (`FixedTimeProvider.cs`) es un `TimeProvider` que siempre devuelve la misma fecha/hora — compartido entre `DatabaseMigrationServiceTests` y `WebApiFactory` desde la Fase 2 mini-fase E (antes vivía como una clase anidada solo dentro del primero; se sacó a su propio fichero en cuanto un segundo sitio lo necesitó). `WebApiFactory` sustituye el `TimeProvider.System` real por uno de estos, fijado a `WebApiFactory.Today` (`2026-06-15`), para que los tests de los campos calculados de `RecurringExpensesEndpointsTests` puedan construir gastos con fechas relativas a un "hoy" conocido de antemano, en vez de depender del reloj real de la máquina que ejecute los tests.

---

## ✅ Secuencia de pruebas sugerida

Reproduce el flujo que ya verificamos mientras construíamos la API — un buen orden para ir probando a mano, copiando cada `id` de una respuesta a la siguiente petición:

1. `POST /api/expenses` con `{ "name": "Netflix", "kind": "Subscription", "amount": 15.99 }` → esperado `201`, con `isIncomplete: true` (falta `anchorDate`).
2. `GET /api/expenses/{id}` con el id del paso 1. Esperado `200`, `charges: []`, `priceHistory: []`.
3. `GET /api/expenses` (sin parámetros) → esperado `200`; este gasto debería aparecer (`status` por defecto es `active`).
4. `PUT /api/expenses/{id}` añadiendo `"anchorDate": "2026-01-15"` y `"startDate": "2026-01-15"`, mismo `amount`. Esperado `200`, ahora `isIncomplete: false`. `GET /api/expenses/{id}/` otra vez → `priceHistory` sigue vacío (el importe no cambió).
5. `PUT /api/expenses/{id}` otra vez, cambiando solo `amount` a `17.99`. Esperado `200`. `GET /api/expenses/{id}` → `priceHistory` ahora tiene **un** registro, `17.99`/`15.99`.
6. `POST /api/expenses` con `"kind": 999` (no es un valor definido). Esperado `400`.
7. `POST /api/expenses` con `"name": ""`. Esperado `400`.
8. `POST /api/expenses/{id}/charges` con `{ "date": "2026-11-26", "amount": 17.99 }` → esperado `201`. `GET /api/expenses/{id}` → `charges` tiene ahora un elemento.
9. `DELETE /api/expenses/{id}/charges/{chargeId}` con el id del paso 8 → esperado `204`. `GET /api/expenses/{id}` → `charges` vacío otra vez.
10. `POST /api/expenses/{id}/status` con `{ "status": "Paused" }` → esperado `200`.
11. `POST /api/expenses/{id}/status` otra vez con el **mismo** estado → esperado `400`.
12. `GET /api/expenses` (sin parámetros) → esperado `200`; este gasto **ya no** debería aparecer (está `Paused`, el filtro por defecto es `active`).
13. `GET /api/expenses?status=all` → esperado `200`; aquí sí debería aparecer.
14. `GET /api/expenses/999999` (un id que no existe). Esperado `404`.
15. `DELETE /api/expenses/{id}`. Esperado `204`.
16. `GET /api/expenses/{id}` otra vez. Esperado `404` — el borrado se llevó también `charges`/`priceHistory` (cascada), aunque eso no se ve directamente sin consultar la base de datos a mano.

---

<p align="center"><sub>Última actualización: 2026-12-16</sub></p>

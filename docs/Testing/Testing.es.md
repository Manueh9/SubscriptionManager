# 🧪 Guía de Pruebas Manuales de la API

[🇬🇧 English](./Testing.en.md) | 🇪🇸 **Español**

> Cómo probar a mano los endpoints descritos en la [Referencia de la API](../Api/Api.es.md), ya sea con un fichero `.http` o con una herramienta como Bruno/Postman/Insomnia.
>
> **Estado (Fase 1, en curso)**: los controllers viejos (`Categories`, `Subscriptions`, `PriceHistories`, `Expenses`) se borraron en la mini-fase 2, junto con los ficheros `.http` que los ejercitaban. Hoy la API no tiene ningún endpoint — las opciones A/B y la secuencia de pruebas de abajo se quedan en pausa hasta que existan los controllers nuevos de `RecurringExpense`/`ChargeRecord` (siguiente mini-fase). Lo único que se puede probar de verdad hoy es que el servidor arranca y filtra el `Host` correctamente.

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

**Pendiente.** Los dos ficheros `.http` que había (`SubscriptionManager.API.http`, `...UpcomingRenewals.http`) se borraron con los controllers viejos. Se rehacen contra los endpoints nuevos en la siguiente mini-fase.

---

## 📮 Opción B — Bruno / Postman / Insomnia

Todavía no hay una colección exportada, así que las peticiones se montan a mano:

1. Crea una petición nueva.
2. Pon el método (`GET`/`POST`/`PUT`/`DELETE`) y la URL.
3. Para `POST`/`PUT`, añade una cabecera `Content-Type: application/json` y pega el cuerpo JSON (ver ejemplos en la [Referencia de la API](../Api/Api.es.md) — pendiente de actualizar a los endpoints nuevos).
4. Envía, y comprueba el código de estado contra lo documentado ahí.

Sin ningún endpoint real todavía, no hay un ejemplo concreto que dar — se añadirá en cuanto existan los controllers de `RecurringExpense`.

---

## 🤖 Opción C — Tests automatizados

`backend/tests/SubscriptionManager.API.Tests` es un proyecto xUnit. Desde `backend/tests/SubscriptionManager.API.Tests`:

```
dotnet test
```

Sin controllers todavía, hoy **no hay ningún test a nivel HTTP de negocio** — todo lo que queda son pruebas de infraestructura (arranque, manejo de excepciones, persistencia) y las pruebas unitarias puras de las 4 entidades nuevas de la Fase 1, todas sin servidor ni base de datos real:

- `RecurringExpenseTests` cubre el constructor de la entidad: los valores por defecto (color/icono según `Kind`, `RemindBeforeCharge` calculado a partir de los cobros al año), cuándo un gasto cuenta como incompleto (`IsIncomplete`/`MissingFields`), cada regla de validación (rango de `IntervalCount`, `ActiveMonths` con unidad anual, `AmountMax < AmountMin`, preaviso sin su pareja, color/icono inválidos...), y sus tres métodos de comportamiento (`ChangeStatus`, `ChangeAmount` —con su `PriceHistory`— y `UpdateDetails`, confirmando que este último deja intacta la familia de campos de importe y el `Status`).
- `ChargeRecordTests` cubre el constructor de `ChargeRecord`: que toma el id del `RecurringExpense` que se le pasa, que `BankConcept`/`DedupKey` se guardan cuando se dan, y los tres rechazos (`Amount` no positivo, `BankConcept`/`DedupKey` demasiado largos). Al ser inmutable, no hay ningún método de actualización que testear.
- `ImportProfileTests` cubre `ImportProfile`: que `LastUsedAt` nace igual a `CreatedAt` y que `MarkUsed()` solo mueve el primero, que acepta `AmountColumn` o el par `DebitColumn`/`CreditColumn` pero rechaza las demás combinaciones (ninguno, solo uno de cargo/abono, o los dos sistemas a la vez), que la firma de cabecera tiene que ser un hash SHA-256 válido, y que `DateFormat`/`DecimalSeparator` solo aceptan los valores que el importador sabe reconocer de verdad.
- `AppSettingsTests` cubre `AppSettings`: los valores por defecto (incluida la máscara de pagas extra de junio y diciembre), que `UpdateSettings` cambia los ajustes pero nunca `IsDemo`, y las reglas de rango (`PaydayDay`, `PaymentsPerYear` solo 12 o 14, pagas extra con exactamente 2 meses cuando son 14, `ReminderDaysBefore`, `ReminderHour`).
- `DbUpdateExceptionHandlerTests` llama directamente al manejador con un `DbUpdateException` construido a propósito, confirmando que reclama una violación real de `SQLITE_CONSTRAINT` (`409`) pero deja sin capturar un error transitorio como una base de datos bloqueada (así que sigue dando `500`).
- `TrySaveChangesTests` ejercita el helper de guardado compartido de los controllers contra una base de datos SQLite en memoria real (sin HTTP), usando `ImportProfile.HeaderSignature` (su único índice único hoy) para confirmar que SQLite informa de verdad un duplicado como violación de restricción — la premisa en la que se apoya el helper.
- `DatabaseMigrationServiceTests` deja una base de datos real (en una carpeta temporal) congelada en la primera migración, para confirmar que arrancar con una migración pendiente hace copia de seguridad antes de migrar y conserva solo las 10 copias más recientes; y que si no hay ninguna migración pendiente, no toca nada. De paso (sin que sea su propósito original), es el único test que llama a `Database.Migrate()` de verdad — por eso fue el que detectó, durante la Fase 1, que añadir las `Configuration` nuevas sin una migración que las reflejara hacía que EF Core rechazara arrancar (`PendingModelChangesWarning`); los tests HTTP no se enteraron, porque usan `EnsureCreated()` en vez de migraciones (ver `WebApiFactory.cs`).
- `ConvertToRecurringExpenseMigrationTests` prueba la migración real de la Fase 1 (`Migrations/20261216032503_ConvertToRecurringExpense.cs`) — la que de verdad convierte los datos, no la que EF Core habría generado solo (que borraría todo). Deja una base de datos en la última migración anterior a la Fase 1, inserta filas con SQL crudo (no hay ya ninguna clase `Category`/`Subscription` en C# con la que construirlas), migra a la última, y comprueba el resultado: el `BillingCycle`/`Status` antiguos convertidos a los enums nuevos, `AnchorDate`/`StartDate` recortados a solo fecha, el nombre de la categoría añadido a `Description`, los valores por defecto de color/icono/`RemindBeforeCharge`, la fila semilla de `AppSettings`, y que `PriceHistory` sigue enlazada al gasto correcto. Este test fue el que detectó, en la práctica y no solo sobre el papel, el problema real del `DROP TABLE "Categories"` explicado en [Persistence.es.md](../CodeGuide/Persistence.es.md) — sin datos sembrados de verdad, nunca habría saltado.
- `StartupSecurityTests` llama directamente a `StartupSecurity.EnsureLoopbackOnly` con distintas URLs, confirmando que acepta `localhost`/`127.0.0.1`/`::1` y rechaza cualquier otra cosa (`0.0.0.0`, una IP de red, `*`, `+`).
- `SpanishProblemDetailsTests` llama directamente a `SpanishProblemDetails.Customize` con un `ProblemDetailsContext` construido a mano, confirmando que traduce el `Title` según el código de estado y que convierte las claves de un `ValidationProblemDetails.Errors` a camelCase — sin necesitar un servidor real.
- `UtcDateTimeConvertersTests` llama directamente a `ConvertFromProvider` de los dos *value converters*, confirmando que una fecha con `Kind=Unspecified` (como la que devuelve EF Core al leer de SQLite) sale siempre con `Kind=Utc`.
- `HostFilteringTests` sí es a nivel HTTP: comprueba que una petición de verdad con `Host: evil.example` recibe `400` antes de llegar a ningún controller, y que una con `Host: localhost` no es rechazada por ese filtro (hoy da `404`, porque no hay ningún controller — lo único que confirma este segundo test es que el filtrado de `Host` no es el motivo).

---

## ✅ Secuencia de pruebas sugerida

**Pausada hasta que existan los controllers de `RecurringExpense`/`ChargeRecord`** (siguiente mini-fase de la Fase 1). La secuencia anterior recorría `Categories`/`Subscriptions`/`PriceHistories`/`Expenses`, todos borrados; se reescribirá contra los endpoints nuevos en cuanto existan.

---

<p align="center"><sub>Última actualización: 2026-12-16</sub></p>

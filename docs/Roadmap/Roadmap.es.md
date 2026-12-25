# 🗺️ Hoja de Ruta

[🇬🇧 English](./Roadmap.en.md) | 🇪🇸 **Español**

---

> Este plan sustituye al anterior (identidad visual de tarjetas, esqueleto de frontend sobre el modelo de `Subscription`/`Category`). Desde el 2026-11-21, la referencia es la [Especificación de la V1](../Specification/SpecificationV1.es.md), que transforma la app de gestor de suscripciones a gestor de todos los gastos periódicos del hogar. Las fases de abajo son las del apartado 13 de ese documento.

## 📋 Índice

1. [Estado general](#-estado-general)
2. [Fase 0 — Base](#-fase-0--base)
3. [Fase 1 — Modelo y migración](#-fase-1--modelo-y-migración)
4. [Fase 2 — Motor de calendario y cálculos](#-fase-2--motor-de-calendario-y-cálculos)
5. [Fase 3 — Catálogo](#-fase-3--catálogo)
6. [Fase 4 — Importador](#-fase-4--importador)
7. [Fase 5 — Calendario ICS](#-fase-5--calendario-ics)
8. [Fase 6 — Copia de seguridad y Wallos](#-fase-6--copia-de-seguridad-y-wallos)
9. [Fase 7 — Demo](#-fase-7--demo)
10. [Fase 8 — Frontend](#-fase-8--frontend)
11. [Decisiones ya tomadas](#-decisiones-ya-tomadas)

---

## 🚦 Estado general

| Fase | Qué | Estado |
|---|---|---|
| 0 | Base: licencia/CLA, cabeceras SPDX, ubicación de la BD, seguridad de arranque, `TimeProvider`, mensajes en español | ✅ Hecho |
| 1 | Modelo y migración: `RecurringExpense`, `ChargeRecord`, enums nuevos, fin de `Category` | ✅ Hecho |
| 2 | Motor de calendario y cálculos: resumen, previsión, nómina, hucha, fecha límite de baja | ✅ Hecho |
| 3 | Catálogo de ~33 servicios españoles | ✅ Hecho |
| 4 | Importador de extractos bancarios (Excel/CSV) | ✅ Hecho |
| 5 | Calendario ICS | ✅ Hecho |
| 6 | Copia de seguridad (JSON propio) e importación desde Wallos | ✅ Hecho |
| 7 | Modo demo | ✅ Hecho |
| 8 | Frontend (7 pantallas del prototipo + lo mínimo sin diseño propio) | 🔲 Sin empezar |

---

## 🧱 Fase 0 — Base

- [x] `LICENSE` (AGPL-3.0), `CLA.md`, `CONTRIBUTING.md` en la raíz; sección de licencia en el README; `THIRD-PARTY-NOTICES.md`.
- [x] Cabecera SPDX (`SPDX-License-Identifier` + `Copyright`) en los 42 ficheros `.cs` existentes.
- [x] Ubicación configurable de la base de datos (`%AppData%/SubscriptionManager/data.db`) + copia automática antes de cada migración (conservando las 10 más recientes). Las migraciones pendientes se aplican solas al arrancar.
- [x] Escuchar solo en `127.0.0.1` (la app se niega a arrancar si no), validar la cabecera `Host` (`400` en cualquier otra), límite de subida de 10 MB. CORS se aplaza a la Fase 8, cuando exista un frontend real contra el que configurarlo.
- [x] `TimeProvider` inyectado en el único sitio donde "hoy" decide algo en este momento (`DatabaseMigrationService`, para la marca de tiempo de las copias de seguridad); mensajes de `ProblemDetails`, de los controllers y de las validaciones del dominio, en español puro.

## 🧩 Fase 1 — Modelo y migración

**Completa.** Cubre los puntos 1 a 4 del apartado 2.1 de la especificación:

- [x] Enums nuevos: `ExpenseKind`, `ExpenseStatus`, `IntervalUnit`, `AmountMode`, `NoticeUnit`, `ChargeSource` (`Domain/enum/`), guardados como texto en la base de datos.
- [x] Entidades nuevas: `RecurringExpense` (sustituye a `Subscription`), `ChargeRecord`, `ImportProfile`, `AppSettings` — con su constructor, validaciones y métodos de comportamiento completos (`RecurringExpense.ChangeAmount` incluido).
- [x] Las 4 `Configuration` de Fluent API de las entidades nuevas (`Infrastructure/Persistence/Configurations/`) — precisión decimal, longitudes, índices únicos, relaciones.
- [x] Eliminación de `Subscription`/`Category` (sustituida por `ExpenseKind`) y de `BillingCycle`/`SubscriptionStatus`, junto con sus controllers, DTOs y tests; `PriceHistory` movida a `RecurringExpenseId`; los 4 `DbSet` nuevos en el `DbContext`.
- [x] Migración de EF Core (`ConvertToRecurringExpense`) con conversión de los datos existentes (`BillingCycle`→intervalo, `Status`, fechas, categoría→`Description`, colores/iconos por defecto) y la fila semilla de `AppSettings` — escrita a mano, no la que EF Core generaría solo (que borraría los datos). Validada con un test que siembra el esquema antiguo con filas reales y comprueba la conversión.
- [x] CRUD de gastos, cambio de estado, cobros manuales: `RecurringExpensesController` en `/api/expenses` (`GET`, `GET /{id}`, `POST`, `PUT`, `POST /{id}/status`, `DELETE`, `POST`/`DELETE /{id}/charges/{chargeId}`). Sin los campos calculados del apartado 7.1 (`nextChargeDate`, `cycleProgress`...) — esos son la Fase 2.

## 🧮 Fase 2 — Motor de calendario y cálculos

**Completa.** Cubre los puntos 5 a 8 (apartado 5 de la especificación), troceado en mini-fases — cada una dependía de la anterior:

- [x] **A — Fechas de cobro** (apartado 5.1): `Calculation/ChargeCycleCalculator.cs`, un servicio de cálculo puro (sin EF Core, sin DI — recibe "hoy" como parámetro). Calcula `nextChargeDate`/`previousChargeDate`/`daysUntilNextCharge`/`cycleDays`/`cycleProgress` para el anillo de la tarjeta, siempre desde `AnchorDate` (nunca acumulando sobre el cobro anterior, para no arrastrar el recorte de fin de mes/29 de febrero). Aplica solo el filtro de `ActiveMonths` (no `StartDate`/`EndDate`/`TrialEndDate`, tal cual pide el apartado 5.1 para este par en concreto). Ver [Calculation.es.md](../CodeGuide/Calculation.es.md).
- [x] **B — Importe estimado + coste anual/mensual** (5.2, 5.3): `Calculation/EstimatedChargeCalculator.cs` y `ExpenseCostCalculator.cs`. Reutiliza la fórmula de `chargesPerYear` que ya existía (ahora `internal`) dentro de `RecurringExpense.cs`, en vez de duplicarla.
- [x] **C — Fecha límite de baja + eventos próximos** (5.4, 5.5): `Calculation/CancellationDeadlineCalculator.cs` y `UpcomingEventCalculator.cs`. Necesitaron construir, además, la serie completa de cobros futuros que el apartado 5.1 describe (`RecurringExpenseOccurrences.cs`, con todos sus filtros) — la mini-fase A solo había construido el par reducido para el anillo de la tarjeta. La aritmética común a ambas (`AnchorDate + k × intervalo`) se extrajo a `OccurrenceMath.cs` para no duplicarla.
- [x] **D — Subida de precio + total pagado** (5.6): `Calculation/ExpensePriceInfoCalculator.cs`, con `PriceChange`/`PricePoint`/`ExpensePriceInfo` como resultado. `PriceHistory` ganó un segundo constructor `internal` (solo para tests) que permite fijar `ChangedAt` a una fecha exacta, para poder probar la regla de "últimos 12 meses" sin depender del reloj real.
- [x] **E — Conectar todo a la API de gastos**: los campos calculados del apartado 7.1 en `GET /api/expenses`/`GET /api/expenses/{id}`, y `POST /api/expenses/preview`. `RecurringExpensesController` gana un `TimeProvider` (predicho desde la Fase 0). `RecurringExpenseResponse`/`RecurringExpenseDetailResponse` pasan de forma posicional a propiedades `required`/`init`, dado el número de campos. De paso, se detectó y corrigió un hueco real: la API serializaba los enums como números (`"status": 0`) en vez de como texto (`"status": "Active"`, lo que la especificación y la documentación ya asumían) — se añadió un `JsonStringEnumConverter` global en `Program.cs`.
- [x] **F — Ajustes**: `GET`/`PUT /api/settings` (`SettingsController`), apartado 4.7. `GET` crea la fila con los valores por defecto si todavía no existe (una base de datos de test, creada con `EnsureCreated()`, nunca pasa por el `INSERT` que la siembra la migración de la Fase 1).
- [x] **G — Resumen** (5.7): `GET /api/summary` (`SummaryController`), con `Calculation/ExpensesSummaryCalculator.cs`. De paso, se extrajo el redondeo de importes de `RecurringExpensesController` a `Controllers/ApiRounding.cs` (compartido por los dos controllers) y se arregló un hueco real de la mini-fase E: los importes dentro de `UpcomingEvent` se devolvían sin redondear.
- [x] **H — Previsión, nómina y hucha** (5.8, 5.9): `GET /api/forecast?days=90` (`ForecastController`), con `Calculation/ForecastCalculator.cs`. `RecurringExpenseOccurrences` gana `PreviousOccurrence` (el último cobro ≤ una fecha, caminando la misma serie hacia atrás) — necesario para `shouldHaveSaved`; el filtro de los cuatro criterios (meses activos, `StartDate`, `EndDate`, `TrialEndDate`) se extrajo a un método compartido entre las dos direcciones.

## 📚 Fase 3 — Catálogo

**Completa.** Catálogo embebido de ~33 servicios españoles (apartado 10), con patrones de reconocimiento bancario y valores por defecto. El algoritmo de reconocimiento contra conceptos bancarios reales (`bankPatterns`/`kindHints`, apartado 9.6) queda fuera — es del importador, Fase 4; aquí el catálogo solo los guarda.

- [x] **A — Catálogo embebido**: `Catalog/catalog.es.json` (33 elementos + `kindHints`, apartados 10.1-10.3), modelo en C# (`CatalogItem`/`CatalogKindHint`/`CatalogDocument`), `CatalogService` (`Singleton`) lo carga una vez al arrancar. Escollo real resuelto: `.es.` en el nombre del fichero lo hacía caer en la convención de culturas de MSBuild (`WithCulture="false"` en el `.csproj`) — ver [Catalog.es.md](../CodeGuide/Catalog.es.md).
- [x] **B — Endpoints**: `GET /api/catalog?q=` (búsqueda por nombre/alias, sin mayúsculas/tildes, máx. 10) y `GET /api/catalog/{id}` (apartado 7.3), con `CatalogController` y `CatalogService.Search`/`FindById`. Devuelve `CatalogItem` directamente, sin DTO propio — no tiene importes que redondear ni nada de EF Core que esconder.
- [x] **C — `catalogId` en `POST /api/expenses`**: valores por defecto del catálogo para los campos que no vengan (apartado 10.4). `Name`/`Kind`/`IntervalCount`/`IntervalUnit`/`AmountMode` pasan a ser anulables en `RecurringExpenseCreateRequest`, para poder distinguir "no venía" de "venía con el mismo valor que el por defecto" — sin `catalogId`, el comportamiento es idéntico al de antes. De paso, un nombre completamente ausente (no solo en blanco) pasa a dar el mensaje de error en español del dominio, en vez del mensaje automático en inglés de ASP.NET Core.

## 🏦 Fase 4 — Importador

Completa. Lectura de Excel/CSV, detección de cabecera y columnas, normalización, detección de cobros recurrentes, sesiones de importación y confirmación (apartado 9, endpoints del 7.4) — la fase más grande hasta ahora, troceada en 8 mini-fases, cada una sobre la anterior:

- [x] **A — Lectura a cuadrícula** (9.2): `.xlsx`/`.xls` (ExcelDataReader) y `.csv` (CsvHelper 33.1.0 — la 34.x reescribió su API) a una cuadrícula de celdas (`Import/SpreadsheetReader.cs`), detección de formato por contenido (no por extensión), codificación/separador del CSV, límites de 10 MB/50.000 filas. `AssemblyInit.cs` registra `CodePagesEncodingProvider` (necesario para Windows-1252) con un *module initializer*, no una línea en `Program.cs` — así funciona también en los tests puros, que nunca llegan a ejecutar `Main`. Ver [Import.es.md](../CodeGuide/Import.es.md).
- [x] **B — Parseo de fechas e importes** (9.5, el núcleo): `Import/DateParsing.cs` y `AmountParsing.cs`, funciones puras (formatos de fecha, número de serie de Excel, ambigüedad día/mes por columna, formatos de importe, separador decimal por columna convertido en un sistema de votos) — motor de cálculo sin E/S, como `Calculation/`. El parseo de importes delega en `decimal.TryParse` con un `NumberStyles`/`NumberFormatInfo` a medida en vez de código propio para signo/paréntesis/miles.
- [x] **C — Cabecera y asignación de columnas** (9.3, 9.4): `Import/HeaderDetection.cs` puntúa las primeras 30 filas (mayoría de texto, sinónimos, columnas estables debajo) y elige la cabecera, o informa "sin cabecera"; `Import/ColumnDetection.cs` asigna fecha/importe/saldo/cargo-abono/signo/concepto por contenido (saldo distinguido de importe por la relación `saldo[i] ≈ saldo[i-1]+importe[i]` en los dos sentidos de fila), con los sinónimos de `Import/ColumnSynonyms.cs` solo como desempate, y la confianza `High`/`Low` exacta del apartado 9.4. `Import/HeaderSignature.cs` calcula la firma SHA-256 que exige `ImportProfile` (ya existía desde la Fase 1); `Import/SavedImportProfiles.cs` es el puente puro hacia perfiles ya guardados — sin `DbContext`, esa conexión real queda para la mini-fase G.
- [x] **D — Normalización de filas a movimientos** (resto de 9.5): `Import/MovementNormalization.cs` convierte cada fila (ya con su `ColumnMapping`) en un `Movement`, calculando el importe según las tres formas posibles (columna única con signo, cargo−abono, o columna de signo aparte vía el nuevo `Import/SignTokens.cs`, extraído de `ColumnDetection`), y contando en `skippedRows` las filas vacías, sin fecha válida, sin importe o de totales/saldo. `Deduplicate` funde los movimientos idénticos (misma fecha, importe y concepto normalizado) entre los ficheros de una misma sesión — se llama una sola vez, al final, no dentro de la normalización de cada fichero.
- [x] **E — Detección de cobros recurrentes** (9.6) — la pieza más grande, dividida en 5 sub-pasos:
  - [x] E1 — Normalizar el concepto para agrupar (mayúsculas sin tildes, fuera referencias/máscaras/fechas y un prefijo habitual) y agrupar los cargos por ese concepto normalizado idéntico: `Import/ConceptGrouping.cs`. `Import/TextNormalization.cs` ganó `StripAccents`/`CollapseWhitespace` como métodos propios, reutilizados aquí en mayúsculas en vez de las minúsculas de `Normalize`.
  - [x] E2 — Separar cada grupo en series (día del mes ±3, importe fijo ±1 %/variable a la media más cercana): `Import/SeriesSplitting.cs`. La densidad de cargos por mes natural (no el hueco entre cargos) decide si hace falta separar — distingue un servicio semanal de dos mensuales intercalados, que por huecos se confundirían.
  - [x] E3 — Clasificar cada serie: intervalo por mediana de días, regularidad, modo de importe, confianza `High`/`Medium`/cajón "probablemente no son gastos fijos": `Import/SeriesClassification.cs`. Todavía sin catálogo — las dos subidas de confianza que dependen de él (`High` con 2+ cargos, `Medium` con 1 solo cargo) se añaden en E4.
  - [x] E4 — Catálogo: `bankPattern` (patrón más largo gana), `kindHints`, caso luz/gas, fusión de grupos que coincidan con el mismo elemento y formen una serie regular juntos: `Import/CatalogMatching.cs` (emparejamiento + subida de confianza a `High`) e `Import/SeriesMerging.cs` (fusión). La fusión no se decide con una comprobación de regularidad directa, sino volviendo a pasar los cargos combinados por `SeriesSplitting` — dos servicios de verdad distintos (p. ej. dos suscripciones de Apple en días distintos) pueden parecer "regulares" al combinarse, pero `SeriesSplitting` los vuelve a separar.
  - [x] E5 — Casos especiales (cargo único anual, 2 cargos sin intervalo, transferencias) y ensamblar cada propuesta final (`detectionId`, nombre/tipo/color/icono, importe, `anchorDate`, confianza, `movements`, `catalogId`): `Import/RecurringChargeDetection.cs`. Las transferencias no necesitaron ningún código — `ConceptGrouping` ya las trata como un prefijo habitual más. `SeriesClassification.MedianGapDays` (añadido a lo que ya existía de E3) da un intervalo informativo en días al cajón de "probablemente no son gastos fijos" cuando el contenido no encaja en ningún cubo con nombre.
- [x] **F — Anuales sugeridos** (9.7): `Import/AnnualSuggestions.cs`. Con menos de 13 meses de movimientos, sugiere los elementos del catálogo `suggestIfMissing` que no se hayan detectado.
- [x] **G — Sesiones y endpoints de análisis** (9.9, 7.4) — dividida en 5 sub-pasos:
  - [x] G1 — Sesión en memoria: `Import/FileAnalysis.cs` (raíz de composición pura: lectura + selección de hoja + cabecera/columnas con `ImportProfile` real + movimientos) y la carpeta nueva `Imports/` (`ImportedFile`, `ImportSession`, `ImportSessionStore` sobre `IMemoryCache`, caducidad deslizante de 30 minutos). De paso, arregló un fallo real en `ColumnDetection` (una fila completamente en blanco penalizaba a la columna de importe igual que un cargo/abono a medias). Sin endpoints todavía.
  - [x] G2 — `POST /api/imports` y `POST /api/imports/{id}/files`: suben un fichero, crean o amplían la sesión, devuelven la respuesta de 7.4. Incluye el 404 común de sesión caducada: `Controllers/ImportsController.cs`, DTOs nuevos en `DTO/` (`ImportSessionResponse`, `ImportedFileResponse`, `ImportColumnMappingResponse`, `MovementResponse`).
  - [x] G3 — `PUT /api/imports/{id}/files/{fileId}/mapping`: corrige a mano la asignación de columnas o la hoja y vuelve a analizar. `FileAnalysis.Analyze` deriva el separador decimal del contenido cuando el `mapping` manual no lo trae; la hoja se mantiene si no se corrige explícitamente, nunca se vuelve a elegir sola.
  - [x] G4 — `GET /api/imports/{id}/detections`: el apartado 9.6/9.7 entero sobre los movimientos de toda la sesión: `Import/SessionDetection.cs`. Al cablearlo de verdad aparecieron dos huecos reales de E4/E5, ya corregidos: `SeriesMerging.MergeByCatalog` perdía el `CatalogItem` de las series que no llegaban a fusionarse (ahora lo devuelve siempre, fusionadas o no); y el caso especial del cargo único anual exigía un `CatalogItem` concreto, cuando la mayoría de los seguros del catálogo real solo se reconocen por `kindHint` (ahora acepta también un `kindHint` anual).
  - [x] G5 — `DELETE /api/imports/{id}`: cancela y borra la sesión. El endpoint más corto del controller — `sessions.Remove(id)` sobre `IMemoryCache`, sin ninguna transacción ni recurso aparte que liberar. Con esto se cierra la mini-fase G entera.
- [x] **H — Confirmar (commit)** (9.8) — dividida en 3 sub-pasos, con ella se cierra la Fase 4 entera:
  - [x] H1 — `POST /api/imports/{id}/commit`: crea un `RecurringExpense` y sus `ChargeRecord` por cada detección aceptada, dentro de una transacción (la primera del proyecto), y borra la sesión al terminar. Todavía sin fusión con gastos existentes ni `priceChangeCandidates`. `Import/ChargeDedupKey.cs` calcula la clave de deduplicación de cada cobro.
  - [x] H2 — Fusión con un gasto existente por `catalogId` o por el mismo nombre y tipo (`FindExistingExpenseAsync`): añade solo los cobros nuevos en vez de duplicar el gasto (`AddNewChargesAsync`, saltando los que ya existan por `DedupKey`), y reporta `priceChangeCandidates` para gastos `Fixed` con un importe recién importado distinto del actual — sin cambiarlo; eso lo hace el `PUT` normal si el usuario acepta. `ImportsCommitEndpointTests` pasó a un `WebApiFactory` nuevo por test (no `IClassFixture` compartido), porque la fusión por catalogId/nombre+tipo ya depende de qué gastos existan previamente en la base de datos.
  - [x] H3 — Acepta los `catalogId` de los anuales sugeridos marcados (`AcceptedAnnualCatalogIds`, nuevo campo del cuerpo): crea un gasto incompleto por cada uno con los valores por defecto del catálogo (`NewExpenseFromCatalog`), sin `amount` ni `anchorDate`, exactamente como un alta manual desde `POST /api/expenses` — ni siquiera comprueba si ya existe un gasto con ese `catalogId`, porque tampoco lo hace un alta manual (no hay índice único sobre `CatalogId`). Un `catalogId` desconocido se ignora sin error.

## 📅 Fase 5 — Calendario ICS

Completa. Generador de `.ics` con cobros, fechas límite y avisos (apartado 11.3), troceada en 4 mini-fases:

- [x] **A — Formato RFC 5545 puro**: `Calendar/IcsFormatting.cs`. Escapa `\`, `;`, `,` y saltos de línea (la barra invertida primero, para no escapar dos veces las barras que los otros escapes introducen) y pliega una línea de contenido a 75 octetos — medidos en bytes UTF-8, no en `string.Length` — sin partir un carácter multibyte por la mitad. No añade el CRLF final de cada línea física; eso es cosa del ensamblado del documento completo (mini-fase C).
- [x] **B — Constructores de eventos**: `Calendar/IcsEventBuilder.cs`. `BuildCharge` arma el `VEVENT` de un cobro futuro (con `≈` delante del importe si es estimado); `BuildUpcomingEvent` arma el de los cuatro tipos de `Calculation/UpcomingEventCalculator` (fecha límite, fin de promoción/prueba/permanencia) — solo la fecha límite lleva `DESCRIPTION`, porque es la única para la que la spec da texto exacto. Ninguno de los dos recalcula fechas: las reciben ya calculadas por `RecurringExpenseOccurrences`/`UpcomingEventCalculator` de la Fase 2. El disparador del `VALARM` (`BuildTrigger`) traduce días+hora de antelación a una duración relativa a la medianoche del evento, reproduciendo el ejemplo exacto de la spec (7 días a las 9:00 → `TRIGGER:-P6DT15H`).
- [x] **C — Ensamblado del calendario**: `Calendar/IcsCalendarBuilder.cs`. Un único método sirve tanto "todos los gastos" como "un gasto solo" (mini-fase D) — la diferencia es solo cuántos elementos trae la lista que recibe. Ventana de 12 meses con `DateOnly.AddMonths(12)`, no un número fijo de días. `Calculation/UpcomingEventCalculator` ganó un parámetro `horizon` opcional (por defecto `hoy+90`, como siempre) para que este ensamblado pudiera pedirle la misma lógica de los cuatro tipos de evento con la ventana de 12 meses, sin duplicarla — los llamadores anteriores (resumen, detalle de gasto) no cambiaron.
- [x] **D — Endpoints**, cierra la Fase 5 entera: `GET /api/calendar.ics` (`CalendarController.cs`, nuevo — "el calendario completo" no pertenece a ningún recurso existente) y `GET /api/expenses/{id}/calendar.ics` (`RecurringExpensesController.GetCalendar`, junto al resto de endpoints de ese recurso). Los dos llaman al mismo `IcsCalendarBuilder.Build`, solo cambia cuántos gastos trae la lista; `File(bytes, "text/calendar; charset=utf-8", "subscription-manager.ics")` deja que ASP.NET Core ponga `Content-Type` y `Content-Disposition: attachment` sin construirlos a mano.

## 💾 Fase 6 — Copia de seguridad y Wallos

Completa. Exportar/restaurar copia JSON propia e importar desde Wallos (apartados 11.1 y 11.2), troceada en 4 mini-fases:

- [x] **A — Exportar backup**: `Backup/BackupDocument.cs`/`BackupBuilder.cs` (puros, sin acceso a la base de datos) arman la copia de seguridad entera — ajustes, cada gasto con todos sus campos propios y sus cobros/historial de precios anidados, perfiles de importación guardados — excluyendo todo lo `IsDemo`. Ningún campo calculado de la Fase 2 viaja en el backup, a propósito: una copia restaurada más tarde debe recalcularlos frescos, no resucitar los de cuando se exportó. `GET /api/backup` (`BackupController.cs`, nuevo) la descarga como `.json` con nombre fechado (`subscription-manager-2026-11-20.json`), serializando a mano con la misma configuración JSON (camelCase, enums como su nombre) que usa el resto de la API — inyectada vía `IOptions<Microsoft.AspNetCore.Mvc.JsonOptions>`, no reconstruida aparte.
- [x] **B — Restaurar backup**: `POST /api/backup/restore` (multipart). Valida `format`/`version` antes de cualquier efecto secundario; fuerza un `PRAGMA wal_checkpoint(FULL)` y copia el `.db` a `backups/` (`DatabaseMigrationService.BackUpNow`, extraído del arranque y ahora público, reutilizado tal cual); dentro de una transacción, `ExecuteDeleteAsync` por tabla (hijos antes que padres) y recarga cada fila desde la copia — los ids nacen nuevos, pero `PriceHistory.ChangedAt` se restaura exacto (su constructor `internal`, porque es un dato real del corte de 12 meses del apartado 5.6, no metadatos); el estado de cada gasto se restaura con `ChangeStatus` cuando no es `Active` (el constructor siempre arranca ahí). Si algo falla, la transacción se deshace sola y no cambia nada.
- [x] **C — Motor de mapeo de Wallos**: `Wallos/*.cs`. `WallosJsonParsing` aplana los dos formatos de Wallos (claves legibles o de fila de base de datos, sin distinguir mayúsculas, array suelto o envuelto en `subscriptions`) a un único `WallosRawSubscription`; `WallosAmountMapping`/`WallosCycleMapping`/`WallosDateParsing`/`WallosStatusMapping`/`WallosKindMapping` resuelven cada campo por separado, con su propio aviso cuando algo no se reconoce (moneda que no es EUR, ciclo no reconocido); `WallosKindMapping` empareja por nombre/alias de catálogo con coincidencia **exacta** (no por subcadena, a diferencia de `CatalogService.Search`), y cae a la categoría de Wallos si no hay coincidencia. `WallosImportMapping.ParseAndMap` ata todo junto — la única función que la mini-fase D necesitará llamar. Pendiente, antes de cerrar la Fase 6 entera: verificar el mapeo contra un fichero real exportado de una instancia de Wallos (hasta entonces, fixtures sintéticos, misma decisión que ya se tomó para los extractos bancarios de la Fase 4).
- [x] **D — Endpoints de Wallos**, con ella se cierra la Fase 6 entera: `POST /api/import/wallos/preview` (sube el fichero, `multipart/form-data`, igual que los otros dos endpoints de subida del proyecto; devuelve los candidatos con sus avisos, nada se guarda) y `POST /api/import/wallos/commit` (crea un gasto por candidato elegido, siempre `AmountMode.Fixed`, dentro de una transacción — sin sesión entre las dos llamadas, sin crear ningún `ChargeRecord` y sin fusionar con un gasto ya existente, porque el apartado 11.2 no pide ninguna de las dos cosas). Pendiente, aunque no bloquea nada: verificar el mapeo de la mini-fase C contra un export real de Wallos.

## 🎭 Fase 7 — Demo

Completa. Modo demo con el juego de datos de prueba, fechas desplazadas a "hoy" (apartado 11.4), troceada en 3 mini-fases:

- [x] **A — El dataset con fechas desplazadas**: `Demo/DemoDataset.cs` (puro) construye los 14 gastos del apartado 6 — el mismo juego de datos, doble propósito: datos de prueba del motor y datos de la demo — con color/icono/`catalogId` del catálogo real, y todas las fechas (referencia, fin de promoción, cobros históricos, cambio de precio) desplazadas por la diferencia entre "hoy" y el 20-nov-2026 fijo del dataset. `Demo/DemoSeeder.cs` lo guarda de verdad (un `SaveChangesAsync` por gasto antes de construir sus cobros, igual que el resto de commits del proyecto; `ChargeSource.Demo`, reservado desde la Fase 1 sin usar hasta ahora). Validado cifra por cifra contra la tabla de "resultados esperados" del apartado 6 entera, reutilizando los calculadores reales de la Fase 2/3 — las 15 comprobaciones pasaron a la primera, el test de aceptación más fuerte del proyecto hasta ahora.
- [x] **B — Los dos endpoints**: `POST /api/demo` (`409 Conflict` si ya existe algún gasto — el primer uso de ese código en todo el proyecto, con su propia traducción nueva en `SpanishProblemDetails`; si no, siembra el dataset y llama a `AppSettings.EnableDemo()` nuevo) y `DELETE /api/demo` (borra `RecurringExpenses.Where(IsDemo)` — sin ningún segundo borrado de `ChargeRecord`, el `ON DELETE CASCADE` real del esquema ya se encarga; `AppSettings.DisableDemo()` nuevo, repone de verdad cada campo a su valor por defecto, no solo los que `EnableDemo` había cambiado).
- [x] **C — Propagar `IsDemo` a lo que cree el usuario mientras dura la demo**, con ella se cierra la Fase 7 entera: `SubscriptionManagerDbContextExtensions.IsDemoActiveAsync()` (nuevo) pregunta una sola vez por petición "¿está la demo activa?"; `RecurringExpensesController` (`Create`, `RegisterCharge`), `ImportsController.Commit` (el gasto sin fusionar, `AddNewChargesAsync`, los anuales aceptados) y `WallosImportController.Commit` lo pasan a cada `RecurringExpense`/`ChargeRecord` que crean. Ningún camino de fusión por `catalogId`/nombre+tipo necesitó cambios: con la demo activa, todo gasto ya existente es, por construcción, un gasto de la demo.

## 🖥 Fase 8 — Frontend

En curso. Las 7 pantallas del prototipo (Bienvenida, Importar, Tu foto, Resumen, Detalle, Previsión, Nuevo gasto) más lo que no está dibujado (menú de ajustes, gastos pausados/incompletos, banda de demo). El [diseño del Dashboard](../Design/Dashboard.es.md) se adapta aquí con los cambios del apartado 12.3 (Gasto en vez de Suscripción, grabado por tipo en vez de por categoría, etc.) — no se descarta. Troceada en 9 mini-fases: **A** cimientos, **B** a **H** las 7 pantallas en el orden exacto del apartado 13 (Resumen, Detalle, Nuevo gasto/Editar, Previsión, Importar, Tu foto, Bienvenida), **I** lo mínimo del apartado 12.2.

- [x] **A — Cimientos**: React 19 + Vite 8 + TypeScript 7 (`npm create vite@latest`), CSS plano (sin Tailwind) y GSAP — sin librería de animación con capa de abstracción propia, igual decisión que el resto del proyecto de evitar dependencias que no hagan falta. `src/styles/tokens.css` recoge los tokens de diseño del tema "medianoche" (único que sale en v1 — los otros tres de `Dashboard.es.md` quedan documentados pero sin cablear), `src/styles/global.css` el reset y las utilidades compartidas (`.tabular-nums`, `.label`, el bloqueo de animación de `prefers-reduced-motion` como red de seguridad además del `gsap.matchMedia()` que hará cada componente). Las dos tipografías (Fraunces, Geist) se autoalojan vía paquetes npm (`@fontsource-variable/fraunces`, `geist`) en vez de un enlace a Google Fonts — el apartado 14 exige que la app no haga ninguna petición de red saliente, y un CDN de fuentes la rompería en el primer pintado de cada pantalla. `src/api/` es el cliente tipado contra `docs/Api/Api.es.md` entero (un `fetch` propio sin librería, con `ApiError` consciente del `ProblemDetails`/`ValidationProblemDetails` en español que ya devuelve el backend) y `src/routes/` lleva un componente vacío por pantalla con el enrutado básico ya montado (`react-router` 7). En el backend, `Program.cs` gana una política de CORS (`AddCors`/`UseCors`, solo en `Development`) para el origen del servidor de desarrollo de Vite (`http://localhost:5173`) — aplazada desde la Fase 0 a propósito, hasta que existiera un frontend real contra el que configurarla.

---

## ✅ Decisiones ya tomadas

- **Rama por fase**: cada fase (`fase-0-base`, `fase-1-modelo`, ...) se fusiona a `main` al cerrarse, para proteger el tag `v0.1.0` mientras dura la reescritura.
- **Sin unicidad de nombre en `RecurringExpense`**: se permite más de un gasto con el mismo nombre.
- **El prototipo de 7 pantallas** se consulta al llegar a la Fase 8, no antes.
- **Extractos bancarios y JSON de Wallos reales**: se añaden como fixtures cuando Manuel los aporte; las Fases 4 y 6 arrancan con fixtures sintéticos.
- **La doc de referencia se mantiene factual**: `Api.md`/`Database.md` solo describen lo implementado; este fichero documenta el plan.

---

<p align="center"><sub>Última actualización: 2026-12-25 (Fase 8, mini-fase A)</sub></p>

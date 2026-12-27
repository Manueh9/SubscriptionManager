# 🌐 Referencia de la API

[🇬🇧 English](./Api.en.md) | 🇪🇸 **Español**

> Endpoints HTTP que expone el backend (API Web de ASP.NET Core), qué espera recibir cada uno y qué devuelve, incluyendo los códigos de estado. Ver [Base de Datos](../Database/Database.es.md) para el esquema subyacente.
>
> **Estado (Fases 2 a 7 completas, Fase 8 — frontend — en curso)**: todos los endpoints del apartado 7 de la especificación están implementados, incluidos los campos calculados del apartado 7.1 (`nextChargeDate`, `cycleProgress`, `cancellationDeadline`, `priceChange`, `totalPaid`, `upcomingEvents`...), `POST /api/expenses/preview` (con relleno de valores por defecto vía `catalogId`, apartado 10.4), `GET`/`PUT /api/settings`, `GET /api/summary`, `GET /api/forecast` y `GET /api/catalog`/`GET /api/catalog/{id}`. Del apartado 7.4 (importación de extractos), ya implementados `POST /api/imports`, `POST /api/imports/{id}/files`, `PUT .../mapping`, `GET .../detections`, `DELETE /api/imports/{id}` y `POST .../commit` (crea o fusiona con un gasto existente, reporta `priceChangeCandidates`, y acepta los anuales sugeridos marcados) — Fase 4 entera. Del apartado 11.3 (calendario ICS), `GET /api/calendar.ics` y `GET /api/expenses/{id}/calendar.ics` — Fase 5 entera. Del apartado 11.1 (copia de seguridad), `GET /api/backup` y `POST /api/backup/restore`; del 11.2 (Wallos), `POST /api/import/wallos/preview` y `POST /api/import/wallos/commit` — Fase 6 entera (pendiente de verificar el mapeo contra un export real de Wallos, ver el CodeGuide). Del apartado 11.4 (modo demo), `POST /api/demo` y `DELETE /api/demo`, con `IsDemo` propagado a todo lo que el usuario cree mientras dura la demo — Fase 7 entera. La Fase 8 (frontend) ha empezado: por ahora solo CORS en `Program.cs` para el servidor de desarrollo de Vite (ver la nota de abajo) — todavía ningún endpoint nuevo.

---

## 📋 Índice

1. [Notas generales](#notas-generales)
2. [Expenses](#-expenses)
3. [Settings](#-settings)
4. [Summary](#-summary)
5. [Forecast](#-forecast)
6. [Catalog](#-catalog)
7. [Imports](#-imports)
8. [Calendar](#-calendar)
9. [Backup](#-backup)
10. [Wallos](#-wallos)
11. [Demo](#-demo)
12. [Referencia de códigos de estado](#-referencia-de-códigos-de-estado)

---

## ℹ️ Notas generales <a id="notas-generales"></a>

- URL base (desarrollo local): `http://localhost:<puerto>/api` (el puerto sale de `Properties/launchSettings.json`).
- Todas las peticiones/respuestas usan `Content-Type: application/json`.
- Actualmente **no hay autenticación** — la app es local-first y mono-usuario (ver [Alcance del Proyecto](../ProjectScope/ProjectScope.es.md)).
- CORS (Fase 8, mini-fase A): habilitado solo en `Development`, restringido al origen del servidor de desarrollo de Vite (`http://localhost:5173`) — cualquier otro origen no recibe la cabecera `Access-Control-Allow-Origin`. No hay ninguna política en producción porque todavía no hay nada que sirva el frontend compilado contra un origen distinto.
- ✅ Dos manejadores globales de excepciones (registrados vía `app.UseExceptionHandler()`) convierten los fallos esperados en códigos de estado correctos en vez de un `500` sin control: `ArgumentExceptionHandler` traduce los fallos de las validaciones del dominio (`ArgumentException`/`ArgumentOutOfRangeException` — un `name` vacío, un `amount` que no cuadra con `amountMode`, un cambio de estado al mismo valor...) en `400 Bad Request`. `DbUpdateExceptionHandler` (violaciones reales de restricciones de base de datos → `409 Conflict`) sigue registrado, pero `RecurringExpensesController` no tiene hoy ninguna escritura que pueda chocar con una restricción única — a diferencia del modelo viejo, `RecurringExpense.Name` no tiene ninguna restricción de unicidad (decidido con Manuel, apartado 4.3). `POST /api/demo` (Fase 7) sí devuelve `409` en la práctica, pero por su cuenta, con `Problem(statusCode: 409, ...)` — no a través de ninguno de estos dos manejadores.
- ✅ `kind`, `intervalUnit`, `amountMode`, `noticeUnit` y `status` se validan contra los valores definidos de su enum (vía `[EnumDataType]`). Un valor no definido (p. ej. `"kind": 999`) se rechaza con `400 Bad Request` por la validación de modelo integrada de `[ApiController]` de ASP.NET Core — nunca llega a la capa de dominio ni se guarda. Esta respuesta tiene una forma algo distinta a la de un `ArgumentException`: `{"title": "Petición no válida.", "status": 400, "errors": {"kind": ["El tipo de gasto indicado no es válido."]}}` (un `ValidationProblemDetails`, no el `ProblemDetails` simple que devuelven los manejadores de excepciones). El título, el mensaje y la clave del diccionario `errors` (en camelCase) se personalizan en `Program.cs`, vía `SpanishProblemDetails.Customize`.
- El filtro `status` de `GET /api/expenses` es distinto: es un `string` normal (admite `"all"`, que no es ningún valor del enum), validado a mano en el controller, no con `[EnumDataType]`.
- ✅ Los enums se serializan como su nombre en C# (`"status": "Active"`, no `"status": 0`) — un `JsonStringEnumConverter` registrado en `Program.cs` vía `AddJsonOptions`. Al deserializar, un valor numérico no definido (`"kind": 999`) todavía se acepta en este paso (`AllowIntegerValues` por defecto) y lo rechaza después `[EnumDataType]`, igual que antes de este converter.
- ✅ Cada gasto que devuelve la API (en cualquiera de estos endpoints, incluida la vista previa) lleva los campos calculados del apartado 7.1, calculados por el motor de `Calculation/` de la Fase 2 contra "hoy" (`TimeProvider`, inyectado en el controller). Ver [Calculation.es.md](../CodeGuide/Calculation.es.md) para cómo se calcula cada uno.

```mermaid
flowchart TD
    Start(["Llega la petición"]) --> MV{"Validación de modelo<br/>(p. ej. [EnumDataType] en<br/>kind / status)"}
    MV -- inválido --> MV400["400 Bad Request<br/>(ValidationProblemDetails)<br/>la acción nunca se ejecuta"]
    MV -- válido --> Action["Se ejecuta la acción del controller"]
    Action -- "fallan las comprobaciones previas<br/>(p. ej. id no encontrado)" --> Explicit["404 Not Found / 400 Bad Request<br/>devueltos por la acción,<br/>con un mensaje específico"]
    Action -- "pasa a SaveChangesAsync" --> Save{"¿Resultado del guardado?"}
    Save -- "correcto" --> Ok["200 / 201 / 204"]
    Action -- "lanza (regla del dominio)" --> EH
    EH{"¿Tipo de excepción sin capturar?"}
    EH -- "ArgumentException /<br/>ArgumentOutOfRangeException" --> AEH["ArgumentExceptionHandler<br/>400 Bad Request"]
    EH -- "cualquier otra cosa" --> Unhandled["500 Internal Server Error"]
```

---

## 📁 Expenses

Gastos periódicos (`RecurringExpense`) y sus cobros manuales (`ChargeRecord`), anidados bajo el gasto al que pertenecen. El historial de precio (`PriceHistory`) no es un recurso propio — va embebido en el detalle de cada gasto.

### `GET /api/expenses?status=active|paused|cancelled|all`

Lista los gastos. `status` por defecto es `active`; `all` lista cualquier estado. Ordenada por `nextChargeDate` ascendente (apartado 7.1) — los gastos sin uno (`Paused`/`Cancelled`/incompletos) van al final.

**Respuesta `200 OK`**
```json
[
  {
    "id": 11,
    "name": "Seguro de hogar",
    "description": "",
    "kind": "Insurance",
    "status": "Active",
    "intervalCount": 1,
    "intervalUnit": "Year",
    "anchorDate": "2027-01-15",
    "activeMonths": null,
    "startDate": "2026-01-15",
    "endDate": null,
    "amountMode": "Fixed",
    "amount": 286.00,
    "amountMin": null,
    "amountMax": null,
    "commitmentEndDate": null,
    "earlyCancellationFee": null,
    "promoEndDate": null,
    "priceAfterPromo": null,
    "trialEndDate": null,
    "noticeAmount": 1,
    "noticeUnit": "Month",
    "remindBeforeCharge": true,
    "remindBeforeDeadline": true,
    "accentColor": "#50BEAA",
    "icon": "home",
    "catalogId": null,
    "isDemo": false,
    "createdAt": "2026-01-15T10:00:00Z",
    "updatedAt": "2026-01-15T10:00:00Z",
    "isIncomplete": false,
    "missingFields": [],
    "nextChargeDate": "2027-01-15",
    "previousChargeDate": "2026-01-15",
    "daysUntilNextCharge": 56,
    "cycleDays": 365,
    "cycleProgress": 0.85,
    "nextChargeAmount": 286.00,
    "isEstimate": false,
    "chargesPerYear": 1,
    "annualCost": 286.00,
    "monthlyEquivalent": 23.83,
    "cancellationDeadline": { "date": "2026-12-15", "daysLeft": 25, "renewalDate": "2027-01-15" },
    "priceChange": { "from": 262.40, "to": 286.00, "percent": 8.99, "fromDate": "2025-01-15", "toDate": "2026-01-15" },
    "totalPaid": 1039.20,
    "inTrial": false,
    "upcomingEvents": [ { "expenseId": 11, "expenseName": "Seguro de hogar", "kind": "Insurance", "accentColor": "#50BEAA", "type": "CancellationDeadline", "date": "2026-12-15", "daysLeft": 25, "renewalDate": "2027-01-15", "noticeAmount": 1, "noticeUnit": "Month" } ]
  }
]
```
Los cinco campos del "anillo" (`nextChargeDate`...`cycleProgress`) van `null` juntos cuando el gasto no tiene cobros previstos (`Paused`/`Cancelled`/incompleto — apartado 5.1); el resto de campos calculados nunca es `null` (`chargesPerYear`/`annualCost`/`monthlyEquivalent`/`nextChargeAmount` valen `0` en ese caso, `cancellationDeadline`/`priceChange` valen `null` individualmente si no aplican, y `upcomingEvents` es `[]`).

**Respuesta `400 Bad Request`** — `status` no es `active`/`paused`/`cancelled`/`all`.

---

### `GET /api/expenses/{id}`

Detalle de un gasto: los mismos campos de arriba, más `charges` (los últimos 24, más reciente primero), `priceHistory` (completo) y `priceHistorySeries` (apartado 5.6 — los puntos del gráfico: los propios `charges` si los hay, si no los puntos de `priceHistory`).

**Respuesta `200 OK`**
```json
{
  "id": 11,
  "name": "Seguro de hogar",
  "...": "... los mismos campos que en la lista ...",
  "charges": [
    { "id": 3, "recurringExpenseId": 11, "date": "2026-11-26", "amount": 61.40, "source": "Manual", "bankConcept": null, "isDemo": false, "createdAt": "2026-11-26T10:00:00Z" }
  ],
  "priceHistory": [
    { "id": 1, "recurringExpenseId": 11, "oldPrice": 262.40, "newPrice": 286.00, "changedAt": "2026-01-15T10:00:00Z" }
  ],
  "priceHistorySeries": [
    { "date": "2026-11-26", "amount": 61.40 }
  ]
}
```

**Respuesta `404 Not Found`** — no existe ningún gasto con ese `id` (cuerpo vacío).

---

### `POST /api/expenses/preview`

Recibe el mismo cuerpo que `POST /api/expenses` y devuelve los campos calculados **sin guardar nada** — alimenta la vista previa "Así se verá" del formulario (apartado 7.1). El gasto de la respuesta tiene `id: 0` (nunca llegó a persistirse) y `charges`/`priceHistory` vacíos a efectos de cálculo (`totalPaid: 0`, sin `priceChange`), porque todavía no existe de verdad.

**Cuerpo** — igual que `POST /api/expenses`.

**Respuesta `200 OK`** — misma forma que un elemento de `GET /api/expenses` (sin `charges`/`priceHistory`/`priceHistorySeries`, que son solo del detalle).

**Respuesta `400 Bad Request`** — las mismas reglas que `POST /api/expenses`.

---

### `POST /api/expenses`

Crea un gasto. `name`/`kind`/`intervalCount`/`intervalUnit`/`amountMode` tienen el valor por defecto del apartado 4.3 si se omiten (`name` solo puede quedar vacío de verdad si tampoco hay `catalogId` que lo rellene — ver abajo). Si falta `anchorDate`, o el importe que le corresponde a `amountMode`, se crea igualmente pero con `isIncomplete: true`.

**Cuerpo mínimo**
```json
{ "name": "Netflix", "kind": "Subscription", "amount": 15.99 }
```

**`catalogId`** (apartado 10.4): si viene y corresponde a un elemento real del catálogo (`GET /api/catalog/{id}`), cada uno de estos campos que la petición **no** incluya se rellena con el valor por defecto de ese elemento: `name`, `kind`, `intervalCount`, `intervalUnit`, `amountMode`, `activeMonths`, `noticeAmount`/`noticeUnit`, `accentColor`, `icon`. Un campo que sí venga en la petición nunca se pisa, aunque coincida por casualidad con lo que el catálogo habría puesto. Un `catalogId` que no existe en el catálogo se ignora en silencio (no rechaza la petición) — el valor se guarda igualmente en `catalogId`.

```json
{ "catalogId": "seguro-hogar", "amount": 286.00, "anchorDate": "2026-01-15" }
```
Con ese cuerpo, el gasto creado sale con `name: "Seguro de hogar"`, `kind: "Insurance"`, `intervalCount: 1`, `intervalUnit: "Year"`, `noticeAmount: 1`, `noticeUnit: "Month"`, `accentColor: "#50BEAA"` e `icon: "home"` — ninguno de ellos estaba en el cuerpo de la petición.

**Respuesta `201 Created`** — el gasto creado, misma forma que `GET /api/expenses/{id}` sin `charges`/`priceHistory`. Cabecera `Location` apuntando a `GET /api/expenses/{id}`.

**Respuesta `400 Bad Request`** — cualquier regla del apartado 4.3 (nombre vacío —ni en la petición ni en el catálogo—, `amountMax < amountMin`, `activeMonths` con unidad anual, preaviso sin su pareja, color/icono inválidos...), o un valor de enum no definido.

---

### `PUT /api/expenses/{id}`

Actualiza un gasto. Si `amountMode` es `Fixed` y `amount` cambia respecto al valor guardado, crea un registro en `PriceHistory` — salvo que el gasto no tuviera todavía ningún importe (estaba incompleto): completarlo por primera vez no genera historial. No se puede cambiar `amountMode`, `amountMin` ni `amountMax` por este camino todavía.

**Respuesta `200 OK`** — el gasto actualizado.

**Respuesta `400 Bad Request`** — una regla del dominio, o intentar dejar sin importe (`null`) un gasto `Fixed`.

**Respuesta `404 Not Found`** — no existe ningún gasto con ese `id`.

---

### `POST /api/expenses/{id}/status`

Cambia el estado de un gasto.

**Cuerpo**
```json
{ "status": "Paused" }
```

**Respuesta `200 OK`** — el gasto actualizado.

**Respuesta `400 Bad Request`** — el nuevo estado es igual al actual, o no es un valor definido.

**Respuesta `404 Not Found`** — no existe ningún gasto con ese `id`.

---

### `DELETE /api/expenses/{id}`

Borra un gasto, junto con sus `charges` y su `priceHistory` (ambos en cascada).

**Respuesta `204 No Content`.**

**Respuesta `404 Not Found`** — no existe ningún gasto con ese `id`.

---

### `POST /api/expenses/{id}/charges`

Registra un cobro manual (`source` siempre `"Manual"` — los importados los crea el importador de la Fase 4, no este endpoint).

**Cuerpo**
```json
{ "date": "2026-11-26", "amount": 61.40 }
```

**Respuesta `201 Created`** — el cobro creado.

**Respuesta `400 Bad Request`** — `amount` no es mayor que cero.

**Respuesta `404 Not Found`** — no existe ningún gasto con ese `id`.

---

### `DELETE /api/expenses/{id}/charges/{chargeId}`

Borra un cobro — solo si pertenece al gasto `{id}` de la ruta.

**Respuesta `204 No Content`.**

**Respuesta `404 Not Found`** — no existe ningún gasto con ese `id`, o ningún cobro con ese `chargeId` **perteneciente a ese gasto**.

---

### `GET /api/expenses/{id}/calendar.ics`

Spec 11.3/7.4: solo los eventos de este gasto — fecha límite de baja, fin de promoción/prueba/permanencia, y sus cobros de los próximos 12 meses. Alimenta el botón "Añadir el límite a mi calendario".

**Respuesta `200 OK`** — fichero `.ics` descargable:
- `Content-Type: text/calendar; charset=utf-8`
- `Content-Disposition: attachment; filename="subscription-manager.ics"`

**Respuesta `404 Not Found`** — no existe ningún gasto con ese `id`.

---

## ⚙️ Settings

Los ajustes de la app (`AppSettings`, apartado 4.7) — una sola fila, sin `id` en la respuesta porque no tiene sentido tener más de una.

### `GET /api/settings`

**Respuesta `200 OK`**
```json
{
  "paydayDay": 25,
  "paymentsPerYear": 14,
  "extraPayMonths": 2080,
  "reminderDaysBefore": 3,
  "reminderHour": 20,
  "isDemo": false
}
```
Si la fila todavía no existe (por ejemplo, una base de datos creada sin pasar por la migración de la Fase 1, como la de los tests), este endpoint la crea con los valores por defecto del apartado 4.7 en vez de devolver `404` — no hay ningún otro sitio por donde pudiera crearse, así que no tendría sentido obligar a un cliente a saber eso de antemano.

---

### `PUT /api/settings`

Actualiza los ajustes. No incluye `isDemo` — activar/desactivar el modo demo es cosa de la Fase 7, no de este endpoint.

**Cuerpo**
```json
{ "paydayDay": 25, "paymentsPerYear": 14, "extraPayMonths": 2080, "reminderDaysBefore": 3, "reminderHour": 20 }
```

**Respuesta `200 OK`** — los ajustes actualizados.

**Respuesta `400 Bad Request`** — cualquier regla del apartado 4.7 (`paymentsPerYear` distinto de 12/14, pagas extra con 14 pagas sin marcar exactamente 2 meses, `paydayDay`/`reminderDaysBefore`/`reminderHour` fuera de rango).

---

## 📊 Summary

### `GET /api/summary`

El resumen del panel principal (apartado 5.7), sobre todos los gastos a la vez.

**Respuesta `200 OK`**
```json
{
  "annualTotal": 1234.56,
  "monthlyTotal": 102.88,
  "activeCount": 8,
  "incompleteCount": 1,
  "trialCount": 0,
  "inactiveCount": 2,
  "next30Days": { "total": 45.97, "count": 3, "until": "2026-07-15" },
  "monthlyToSetAside": 38.50,
  "byKind": [
    {
      "kind": "Insurance",
      "annual": 500.00,
      "monthly": 41.67,
      "expenses": [ { "id": 11, "name": "Seguro de hogar", "annual": 500.00, "monthly": 41.67, "accentColor": "#50BEAA" } ]
    }
  ],
  "upcomingEvents": [ { "expenseId": 11, "expenseName": "Seguro de hogar", "kind": "Insurance", "accentColor": "#50BEAA", "type": "CancellationDeadline", "date": "2026-12-15", "daysLeft": 25, "renewalDate": "2027-01-15", "noticeAmount": 1, "noticeUnit": "Month" } ]
}
```
`annualTotal`/`monthlyTotal`/`activeCount`/`monthlyToSetAside`/`byKind` solo cuentan los gastos activos, completos y que no están en prueba (la frase que abre el apartado 5.7). `incompleteCount`/`trialCount`/`inactiveCount` (pausados + dados de baja) son las otras tres categorías, mutuamente excluyentes con la anterior y entre sí — cada gasto cuenta en una sola de las cuatro. `next30Days` es la excepción explícita de la especificación: si un gasto todavía está en prueba hoy pero su prueba termina dentro de la ventana de 30 días, el cobro real que llega justo después de la prueba sí se cuenta aquí, aunque ese mismo gasto no sume a `annualTotal` ni a `activeCount`. `upcomingEvents` es la lista combinada del apartado 5.5 — los eventos de **todos** los gastos (sin la restricción de arriba: incluye `PromoEnd`/`TrialEnd`/`CommitmentEnd` de cualquier gasto, esté o no entre los que cuentan), reordenados por fecha y luego por nombre.

Sin ningún parámetro — el resumen es siempre sobre todos los gastos, no hay nada que filtrar.

---

## 📅 Forecast

### `GET /api/forecast?days=90`

La previsión de cobros, nómina y hucha (apartados 5.8 y 5.9). `days` entre 1 y 365, por defecto 90 — la ventana es `[hoy, hoy + days]`, inclusive.

**Respuesta `200 OK`**
```json
{
  "charges": [
    { "date": "2026-06-20", "expenseId": 3, "name": "Netflix", "kind": "Subscription", "amount": 15.99, "isEstimate": false, "accentColor": "#8C9BB4" }
  ],
  "months": [
    { "year": 2026, "month": 6, "from": "2026-06-15", "to": "2026-06-30", "isPartial": true, "total": 45.97, "count": 3, "isMostExpensive": false },
    { "year": 2026, "month": 7, "from": "2026-07-01", "to": "2026-09-13", "isPartial": true, "total": 310.20, "count": 9, "isMostExpensive": true }
  ],
  "paydays": [ { "date": "2026-06-25", "isExtraPay": false } ],
  "beforeNextPayday": { "until": "2026-06-25", "total": 15.99, "count": 1 },
  "betweenPaydays": { "from": "2026-06-25", "to": "2026-07-25", "total": 64.80, "count": 2, "includesExtraPay": false },
  "hucha": {
    "monthlyAmount": 38.50,
    "items": [ { "expenseId": 11, "name": "Seguro de hogar", "nextDate": "2027-01-15", "nextAmount": 286.00, "monthlyShare": 23.83, "shouldHaveSaved": 110.25 } ]
  }
}
```
`months` tiene un bloque por cada mes natural que toca la ventana (aunque no tenga ningún cobro), con `from`/`to` recortados a los bordes de la ventana cuando el mes queda cortado (`isPartial: true`). `isMostExpensive` marca exactamente un mes, el de mayor `total` — el primero, si hay empate.

`paydays`/`beforeNextPayday`/`betweenPaydays` van los tres `null` a la vez cuando `GET /api/settings` tiene `paydayDay: null` — sin nómina configurada, no hay nada que calcular aquí. Cuando sí existen, `beforeNextPayday`/`betweenPaydays` no están limitados por `days`: la próxima nómina (y la siguiente) son un hecho real de calendario, así que se calculan igual aunque caigan más allá de la ventana pedida.

`hucha` siempre está presente — sobre los gastos activos, completos, sin prueba en curso y con `chargesPerYear ≤ 6` (igual que `monthlyToSetAside` en el resumen, apartado 5.7). Un gasto sin ningún cobro futuro (p. ej. ya pasó su `endDate`) no aparece en `items`.

**Respuesta `400 Bad Request`** — `days` no está entre 1 y 365.

---

## 📚 Catalog

El catálogo embebido de ~33 servicios españoles conocidos (apartado 10) — datos de solo lectura, ninguno de estos endpoints escribe nada.

### `GET /api/catalog?q=iber`

Busca por nombre y alias, sin distinguir mayúsculas ni tildes. Máximo 10 resultados. Sin `q`, devuelve todo (los 33).

**Respuesta `200 OK`**
```json
[
  {
    "id": "netflix",
    "name": "Netflix",
    "aliases": [],
    "kind": "Subscription",
    "intervalCount": 1,
    "intervalUnit": "Month",
    "amountMode": "Fixed",
    "activeMonths": null,
    "notice": null,
    "suggestIfMissing": false,
    "accentColor": "#E12D37",
    "icon": "play",
    "bankPatterns": ["NETFLIX"],
    "verified": true
  }
]
```

---

### `GET /api/catalog/{id}`

**Respuesta `200 OK`** — el elemento, misma forma que uno de la lista de arriba.

**Respuesta `404 Not Found`** — no existe ningún elemento con ese `id`.

---

## 📥 Imports

El importador de extractos bancarios (apartado 9). Las sesiones viven solo en memoria (`IMemoryCache`, caducidad deslizante de 30 minutos, apartado 9.9) — nunca en la base de datos, y el fichero en sí nunca se escribe en disco. `POST .../commit` (mini-fase H, completa) crea o fusiona los gastos de las detecciones, acepta los anuales sugeridos marcados, y cierra la sesión — con esto se cierra la Fase 4 entera.

### `POST /api/imports`

`multipart/form-data`, campo `file`. Crea una sesión nueva con ese fichero ya analizado.

**Respuesta `200 OK`**
```json
{
  "importId": "8f0c2a1e9b3d4c7f8a6e5d4c3b2a1908",
  "files": [
    {
      "fileId": "a1b2c3d4e5f647a8b9c0d1e2f3a4b5c6",
      "fileName": "movimientos.csv",
      "sheetName": "",
      "sheets": [""],
      "rowCount": 3,
      "dateFrom": "2026-02-01",
      "dateTo": "2026-02-05",
      "mapping": { "dateColumn": 0, "conceptColumn": 1, "amountColumn": 2, "debitColumn": null, "creditColumn": null, "signColumn": null },
      "columns": ["Fecha", "Concepto", "Importe"],
      "mappingConfidence": "High",
      "needsConfirmation": false,
      "usedSavedProfile": false,
      "sampleRows": [{ "date": "2026-02-01", "concept": "SUPERMERCADO", "amount": -45.20 }],
      "skippedRows": 0
    }
  ]
}
```
Un CSV siempre tiene `sheetName: ""` y `sheets: [""]` — un CSV no tiene hojas de verdad (apartado 9.2); un `.xlsx`/`.xls` lleva aquí los nombres reales.

**Respuesta `400 Bad Request`** — fichero de más de 10 MB o con más de 50.000 filas (apartado 9.2), con mensaje en español.

---

### `POST /api/imports/{id}/files`

`multipart/form-data`, campo `file`. Añade otro fichero a la misma sesión (otro banco u otro periodo). Misma forma de respuesta que arriba, con el fichero nuevo sumado a `files`.

**Respuesta `404 Not Found`** — la sesión no existe o ha caducado:
```json
{ "title": "No encontrado.", "status": 404, "detail": "La importación ha caducado. Vuelve a subir el fichero." }
```

---

### `PUT /api/imports/{id}/files/{fileId}/mapping`

Corrige la asignación de columnas, la hoja, o las dos a la vez. Vuelve a analizar ese fichero y devuelve solo su resultado (no la sesión entera).

**Cuerpo de la petición** — los dos campos son opcionales, pero hace falta al menos uno para que corrija algo:
```json
{
  "sheetName": "Movimientos",
  "mapping": { "dateColumn": 0, "conceptColumn": 2, "amountColumn": 3, "debitColumn": null, "creditColumn": null, "signColumn": null }
}
```
Si se omite `mapping`, se vuelve a detectar por contenido (o por perfil guardado) en la hoja indicada. Si se omite `sheetName`, se mantiene la hoja que ya tenía ese fichero — nunca vuelve a elegirla automáticamente por su cuenta. Una asignación corregida a mano siempre queda con `mappingConfidence: "High"` y `needsConfirmation: false`: el propio usuario la acaba de confirmar.

**Respuesta `200 OK`** — el fichero, misma forma que uno de `files` en `POST /api/imports`.

**Respuesta `404 Not Found`** — la sesión no existe o ha caducado (mismo mensaje que arriba), o la sesión existe pero `fileId` no pertenece a ella (sin mensaje especial, igual que `DELETE /api/expenses/{id}/charges/{chargeId}` con un `chargeId` que no existe).

---

### `GET /api/imports/{id}/detections`

Ejecuta el apartado 9.6 (detección de cobros recurrentes) y el 9.7 (anuales sugeridos) sobre los movimientos de **todos** los ficheros de la sesión juntos, cada vez que se llama — no hay ningún estado de detección guardado entre peticiones.

**Respuesta `200 OK`**
```json
{
  "detections": [
    {
      "detectionId": "f1e2d3c4b5a647f8a9b0c1d2e3f4a5b6",
      "name": "Netflix",
      "kind": "Subscription",
      "accentColor": "#E12D37",
      "icon": "play",
      "intervalCount": 1,
      "intervalUnit": "Month",
      "amountMode": "Fixed",
      "amount": 12.99,
      "anchorDate": "2026-02-05",
      "activeMonthsSuggestion": null,
      "confidence": "High",
      "bankConcept": "NETFLIX.COM",
      "movements": [{ "date": "2026-02-05", "concept": "NETFLIX.COM", "amount": -12.99 }],
      "catalogId": "netflix"
    }
  ],
  "discarded": [
    { "detectionId": "...", "name": "Bar La Esquina", "confidence": "NotLikelyFixed", "catalogId": null, "...": "..." }
  ],
  "annualSuggestions": {
    "coveredMonths": 6,
    "items": [{ "id": "ibi", "name": "IBI", "...": "..." }]
  }
}
```
`detections` son los cobros con confianza `High` o `Medium` — los que de verdad se proponen como gastos fijos. `discarded` es el cajón "probablemente no son gastos fijos" del apartado 9.6 (confianza `NotLikelyFixed`), como mucho 10, ordenados por número de cargos. `annualSuggestions.items` reutiliza la forma de `GET /api/catalog` tal cual — son elementos completos del catálogo, no detecciones.

**Respuesta `404 Not Found`** — la sesión no existe o ha caducado (mismo mensaje que los otros endpoints de importación).

---

### `POST /api/imports/{id}/commit`

Confirma las detecciones aceptadas y los anuales sugeridos marcados, dentro de una transacción. Por cada detección: si ya existe un `RecurringExpense` con el mismo `catalogId` o el mismo nombre y tipo, le añade solo los `ChargeRecord` que todavía no tuviera (los duplicados se saltan por `DedupKey`); si no existe, crea un gasto nuevo con sus cobros. Si el gasto existente es `Fixed` y su `Amount` actual no coincide con el importe recién importado, lo reporta en `priceChangeCandidates` **sin cambiarlo** — la interfaz decide si pregunta al usuario y, si acepta, hace el `PUT /api/expenses/{id}` normal. Por cada `catalogId` anual aceptado (mini-fase H3): crea un gasto **incompleto** (sin `amount` ni `anchorDate`) con los valores por defecto del catálogo, igual que un alta manual desde `POST /api/expenses` — un `catalogId` que ya no exista en el catálogo se ignora. Borra la sesión al terminar.

**Cuerpo de la petición** — las detecciones que la interfaz ya tenía de `GET .../detections`, con los cambios del usuario ya aplicados (nombre, tipo, importe, intervalo, meses activos), más los `catalogId` de `annualSuggestions.items` que el usuario haya marcado. Sin ningún `detectionId`: las detecciones no se guardan entre peticiones, así que no hay nada contra lo que buscar uno.
```json
{
  "detections": [
    {
      "name": "Netflix", "kind": "Subscription", "accentColor": "#E12D37", "icon": "play",
      "intervalCount": 1, "intervalUnit": "Month", "amountMode": "Fixed", "amount": 12.99,
      "anchorDate": "2026-02-05", "activeMonths": null, "catalogId": "netflix",
      "movements": [{ "date": "2026-02-05", "concept": "NETFLIX.COM", "amount": -12.99 }]
    }
  ],
  "acceptedAnnualCatalogIds": ["ibi"]
}
```

**Respuesta `200 OK`** — un gasto nuevo de detección y un gasto incompleto anual (`createdExpenseIds`), y, aparte, un extracto posterior que fusiona con el Netflix ya existente y detecta una subida de precio:
```json
{ "createdExpenseIds": [42, 43], "updatedExpenseIds": [], "priceChangeCandidates": [] }
```
```json
{ "createdExpenseIds": [], "updatedExpenseIds": [42], "priceChangeCandidates": [{ "expenseId": 42, "currentAmount": 12.99, "newAmount": 13.99 }] }
```

**Respuesta `404 Not Found`** — la sesión no existe o ha caducado (mismo mensaje que los otros endpoints de importación).

---

### `DELETE /api/imports/{id}`

Cancela y borra la sesión — ningún fichero ni ninguna detección sobrevive. No hace falta haber llegado a `GET .../detections` antes; se puede cancelar en cualquier momento.

**Respuesta `204 No Content`** — sin cuerpo.

**Respuesta `404 Not Found`** — la sesión no existe o ya ha caducado (mismo mensaje que los demás endpoints de importación).

---

## 📅 Calendar

El calendario `.ics` (apartado 11.3). Generador propio, sin librerías externas — ver [Calendar.es.md](../CodeGuide/Calendar.es.md).

### `GET /api/calendar.ics`

Calendario completo de los próximos 12 meses: un evento por cada cobro futuro de cada gasto, su fecha límite de baja, y el fin de cualquier promoción/prueba/permanencia.

**Respuesta `200 OK`** — fichero `.ics` descargable:
- `Content-Type: text/calendar; charset=utf-8`
- `Content-Disposition: attachment; filename="subscription-manager.ics"`

El fichero no se actualiza solo — si cambia algún gasto, hay que volver a generarlo.

---

## 💾 Backup

La copia de seguridad en un JSON propio (apartado 11.1) — ver [Backup.es.md](../CodeGuide/Backup.es.md).

### `GET /api/backup`

Exporta todo: ajustes, gastos con sus cobros e historial de precios, y perfiles de importación guardados. Excluye cualquier dato `IsDemo`. Ningún campo calculado (los de la Fase 2: `nextChargeDate`, `cycleProgress`...) viaja en el backup — solo las columnas que de verdad se guardan.

**Respuesta `200 OK`** — fichero `.json` descargable:
- `Content-Type: application/json; charset=utf-8`
- `Content-Disposition: attachment; filename="subscription-manager-2026-11-20.json"` (la fecha es la del momento de la exportación)

```json
{
  "format": "subscription-manager-backup",
  "version": 1,
  "exportedAt": "2026-11-20T18:00:00Z",
  "settings": { "paydayDay": 25, "paymentsPerYear": 12, "extraPayMonths": 2080, "reminderDaysBefore": 7, "reminderHour": 9, "isDemo": false },
  "expenses": [
    {
      "id": 42, "name": "Netflix", "kind": "Subscription", "amountMode": "Fixed", "amount": 14.99,
      "charges": [{ "id": 101, "date": "2026-11-15", "amount": 14.99, "source": "Manual" }],
      "priceHistory": []
    }
  ],
  "importProfiles": []
}
```

---

### `POST /api/backup/restore`

Spec 11.1: restaura una copia de seguridad (multipart, campo `file`). Valida `format`/`version`, copia el `.db` actual a `backups/` por seguridad, y **sustituye todos los datos actuales** por los de la copia, dentro de una transacción — si algo falla, no se cambia nada. Los ids de cada fila nacen nuevos al restaurar (no se reutilizan los del fichero); el historial de precios conserva su fecha exacta.

**La interfaz debe pedir confirmación antes de llamar a este endpoint**: "Se sustituirán todos tus datos actuales".

**Respuesta `204 No Content`.**

**Respuesta `400 Bad Request`** — el fichero no es un JSON válido, no es una copia de seguridad reconocida (`format` no coincide), o su `version` no está soportada.

---

## 📲 Wallos

Importar suscripciones desde un export de Wallos (apartado 11.2) — ver [Wallos.es.md](../CodeGuide/Wallos.es.md). Sin ninguna sesión: `commit` recibe la lista completa de candidatos elegidos, ya editados si hace falta, no un identificador de algo guardado en el paso anterior.

### `POST /api/import/wallos/preview`

Sube el JSON exportado por Wallos (multipart, campo `file`) y devuelve la lista entera de suscripciones mapeadas, con sus avisos — nada se guarda todavía. Acepta los dos formatos de Wallos (claves legibles o de fila de base de datos, sin distinguir mayúsculas), como array suelto o envuelto en `subscriptions`.

**Respuesta `200 OK`**
```json
{
  "candidates": [
    {
      "name": "Netflix", "kind": "Subscription", "accentColor": "#E12D37", "icon": "play", "catalogId": "netflix",
      "intervalCount": 1, "intervalUnit": "Month", "amount": 12.99, "anchorDate": "2027-02-15",
      "status": "Active", "description": "Shared with family\nhttps://netflix.com",
      "warnings": []
    },
    {
      "name": "Mystery Charge", "kind": "Subscription", "accentColor": null, "icon": null, "catalogId": null,
      "intervalCount": 1, "intervalUnit": "Month", "amount": 9.99, "anchorDate": null,
      "status": "Active", "description": "",
      "warnings": ["Ciclo no reconocido: revísalo"]
    }
  ]
}
```

**Respuesta `400 Bad Request`** — el fichero no es un JSON válido.

---

### `POST /api/import/wallos/commit`

Crea un gasto por cada candidato que trae el cuerpo (los que el usuario eligió importar, con los cambios que haya hecho), dentro de una transacción. Siempre `AmountMode: Fixed` — Wallos solo da un precio único. No crea ningún `ChargeRecord` (Wallos no trae historial de cobros) ni comprueba si ya existe un gasto igual (el apartado 11.2 no lo pide).

**Cuerpo de la petición** — la misma forma que cada elemento de `candidates` en la respuesta de `preview`, sin `warnings`:
```json
{
  "candidates": [
    {
      "name": "Netflix", "kind": "Subscription", "accentColor": null, "icon": null, "catalogId": "netflix",
      "intervalCount": 1, "intervalUnit": "Month", "amount": 12.99, "anchorDate": "2027-02-15",
      "status": "Active", "description": ""
    }
  ]
}
```

**Respuesta `200 OK`**
```json
{ "createdExpenseIds": [42] }
```

---

## 🎭 Demo

El modo demo (apartado 11.4) — ver [Demo.es.md](../CodeGuide/Demo.es.md).

### `POST /api/demo`

Carga el juego de datos de prueba del apartado 6 (14 gastos), con `IsDemo = true` y todas sus fechas desplazadas para que siempre parezca actual. Pone `AppSettings.IsDemo = true`, nómina el día 28, 14 pagas.

**Respuesta `204 No Content`.**

**Respuesta `409 Conflict`** — ya existe al menos un gasto (de cualquier tipo). El modo demo solo se puede activar con la lista de gastos vacía.

---

### `DELETE /api/demo`

Borra todos los gastos (y sus cobros/historial, en cascada) marcados `IsDemo`, y devuelve los ajustes a sus valores por defecto.

**Respuesta `204 No Content`.**

---

## 🔢 Referencia de códigos de estado

| Código | Significado | Cuándo se usa |
|---|---|---|
| `200 OK` | Éxito, con cuerpo de respuesta | `GET`, `PUT` y `POST /status` exitosos (todos devuelven el gasto actualizado, para que el cliente no necesite un `GET` aparte); también `POST /api/expenses/preview` (nunca `201`, porque no crea nada). |
| `201 Created` | Recurso creado | `POST /api/expenses` y `POST /api/expenses/{id}/charges`. Incluye una cabecera `Location`. `POST /api/imports/{id}/commit` también crea gastos, pero devuelve `200` (puede crear varios a la vez; no hay una sola `Location` que tenga sentido). |
| `204 No Content` | Éxito, sin cuerpo | `DELETE` exitoso (del gasto, de un cobro, o de una sesión de importación). |
| `400 Bad Request` | Fallo de validación del dominio, o de un enum | Una regla del apartado 4.3, un `status` de filtro no reconocido, un cambio de estado al mismo valor, un `amount` de cobro no positivo, una regla del apartado 4.7 de `PUT /api/settings`, un `days` fuera de 1-365 en `GET /api/forecast`, o un valor de enum no definido. |
| `404 Not Found` | El recurso no existe | `GET`/`PUT`/`DELETE`/`POST /status`/`POST /charges`/`DELETE /charges/{chargeId}` con un `id` (o `chargeId`) que no existe; `GET /api/catalog/{id}` con un `id` de catálogo que no existe; o cualquier endpoint de `/api/imports` que necesite una sesión (`POST .../files`, `PUT .../mapping`, `GET .../detections`, `POST .../commit`, `DELETE`) con una que no existe o ha caducado (o, en `PUT .../mapping`, un `fileId` que no pertenece a la sesión). |
| `409 Conflict` | El estado actual del servidor impide la operación, no el cuerpo de la petición | `POST /api/demo` cuando ya existe al menos un gasto. |
| `500 Internal Server Error` | Excepción realmente sin manejar | No se espera en uso normal. |

---

<p align="center"><sub>Última actualización: 2026-12-25 (Fase 8, mini-fase A)</sub></p>

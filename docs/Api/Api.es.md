# 🌐 Referencia de la API

[🇬🇧 English](./Api.en.md) | 🇪🇸 **Español**

> Endpoints HTTP que expone el backend (API Web de ASP.NET Core), qué espera recibir cada uno y qué devuelve, incluyendo los códigos de estado. Ver [Base de Datos](../Database/Database.es.md) para el esquema subyacente.
>
> **Estado (Fase 1 completa, Fase 2 pendiente)**: estos son los endpoints reales de `RecurringExpense`, pero **sin** los campos calculados del apartado 7.1 de la especificación (`nextChargeDate`, `cycleProgress`, `cancellationDeadline`, `priceChange`, `totalPaid`, `upcomingEvents`...) — esos necesitan el motor de calendario de la Fase 2, todavía sin construir. `GET /api/summary`, `GET /api/forecast` y `POST /api/expenses/preview` tampoco existen todavía, por el mismo motivo.

---

## 📋 Índice

1. [Notas generales](#notas-generales)
2. [Expenses](#-expenses)
3. [Referencia de códigos de estado](#-referencia-de-códigos-de-estado)

---

## ℹ️ Notas generales <a id="notas-generales"></a>

- URL base (desarrollo local): `http://localhost:<puerto>/api` (el puerto sale de `Properties/launchSettings.json`).
- Todas las peticiones/respuestas usan `Content-Type: application/json`.
- Actualmente **no hay autenticación** — la app es local-first y mono-usuario (ver [Alcance del Proyecto](../ProjectScope/ProjectScope.es.md)).
- ✅ Dos manejadores globales de excepciones (registrados vía `app.UseExceptionHandler()`) convierten los fallos esperados en códigos de estado correctos en vez de un `500` sin control: `ArgumentExceptionHandler` traduce los fallos de las validaciones del dominio (`ArgumentException`/`ArgumentOutOfRangeException` — un `name` vacío, un `amount` que no cuadra con `amountMode`, un cambio de estado al mismo valor...) en `400 Bad Request`. `DbUpdateExceptionHandler` (violaciones reales de restricciones de base de datos → `409 Conflict`) sigue registrado, pero `RecurringExpensesController` no tiene hoy ninguna escritura que pueda chocar con una restricción única — a diferencia del modelo viejo, `RecurringExpense.Name` no tiene ninguna restricción de unicidad (decidido con Manuel, apartado 4.3) — así que, de los endpoints de abajo, ninguno devuelve `409` en la práctica todavía.
- ✅ `kind`, `intervalUnit`, `amountMode`, `noticeUnit` y `status` se validan contra los valores definidos de su enum (vía `[EnumDataType]`). Un valor no definido (p. ej. `"kind": 999`) se rechaza con `400 Bad Request` por la validación de modelo integrada de `[ApiController]` de ASP.NET Core — nunca llega a la capa de dominio ni se guarda. Esta respuesta tiene una forma algo distinta a la de un `ArgumentException`: `{"title": "Petición no válida.", "status": 400, "errors": {"kind": ["El tipo de gasto indicado no es válido."]}}` (un `ValidationProblemDetails`, no el `ProblemDetails` simple que devuelven los manejadores de excepciones). El título, el mensaje y la clave del diccionario `errors` (en camelCase) se personalizan en `Program.cs`, vía `SpanishProblemDetails.Customize`.
- El filtro `status` de `GET /api/expenses` es distinto: es un `string` normal (admite `"all"`, que no es ningún valor del enum), validado a mano en el controller, no con `[EnumDataType]`.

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

Lista los gastos. `status` por defecto es `active`; `all` lista cualquier estado.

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
    "anchorDate": "2026-01-15",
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
    "missingFields": []
  }
]
```

**Respuesta `400 Bad Request`** — `status` no es `active`/`paused`/`cancelled`/`all`.

---

### `GET /api/expenses/{id}`

Detalle de un gasto: los mismos campos de arriba, más `charges` (los últimos 24, más reciente primero) y `priceHistory` (completo).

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
  ]
}
```

**Respuesta `404 Not Found`** — no existe ningún gasto con ese `id` (cuerpo vacío).

---

### `POST /api/expenses`

Crea un gasto. Solo `name` y `kind` son obligatorios; todo lo demás tiene el valor por defecto del apartado 4.3 de la especificación si se omite. Si falta `anchorDate`, o el importe que le corresponde a `amountMode`, se crea igualmente pero con `isIncomplete: true`.

**Cuerpo mínimo**
```json
{ "name": "Netflix", "kind": "Subscription", "amount": 15.99 }
```

**Respuesta `201 Created`** — el gasto creado, misma forma que `GET /api/expenses/{id}` sin `charges`/`priceHistory`. Cabecera `Location` apuntando a `GET /api/expenses/{id}`.

**Respuesta `400 Bad Request`** — cualquier regla del apartado 4.3 (nombre vacío, `amountMax < amountMin`, `activeMonths` con unidad anual, preaviso sin su pareja, color/icono inválidos...), o un valor de enum no definido.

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

## 🔢 Referencia de códigos de estado

| Código | Significado | Cuándo se usa |
|---|---|---|
| `200 OK` | Éxito, con cuerpo de respuesta | `GET`, `PUT` y `POST /status` exitosos (todos devuelven el gasto actualizado, para que el cliente no necesite un `GET` aparte). |
| `201 Created` | Recurso creado | `POST /api/expenses` y `POST /api/expenses/{id}/charges`. Incluye una cabecera `Location`. |
| `204 No Content` | Éxito, sin cuerpo | `DELETE` exitoso (del gasto o de un cobro). |
| `400 Bad Request` | Fallo de validación del dominio, o de un enum | Una regla del apartado 4.3, un `status` de filtro no reconocido, un cambio de estado al mismo valor, un `amount` de cobro no positivo, o un valor de enum no definido. |
| `404 Not Found` | El recurso no existe | `GET`/`PUT`/`DELETE`/`POST /status`/`POST /charges`/`DELETE /charges/{chargeId}` con un `id` (o `chargeId`) que no existe. |
| `500 Internal Server Error` | Excepción realmente sin manejar | No se espera en uso normal. |

---

<p align="center"><sub>Última actualización: 2026-12-16</sub></p>

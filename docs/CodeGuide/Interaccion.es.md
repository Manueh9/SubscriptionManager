# 🔬 Guía de Código — Cómo se unen frontend y backend

[← Índice](./CodeGuide.es.md)

[CodeGuide.es.md](./CodeGuide.es.md) explica el backend como sistema cerrado (una petición HTTP que ya ha llegado); [Frontend.es.md](./Frontend.es.md) explica el frontend pantalla a pantalla. Ninguno de los dos cuenta **cómo una sí misma empieza** — qué pasa entre que alguien hace clic en el navegador y esa petición HTTP aparece. Esta guía es ese puente: un recorrido real, de principio a fin, de una acción de usuario conocida.

El ejemplo elegido — dar de alta un gasto nuevo desde el formulario — es representativo porque toca las piezas que *cualquier* otra pantalla de la app también usa: un formulario controlado por React, el cliente HTTP compartido de `api/`, un controller real del backend, y la navegación de vuelta tras guardar. Todo lo que aparece aquí (código y SQL) es real, verificado contra el backend en marcha.

---

## El recorrido completo

### 1. El clic — `routes/ExpenseForm.tsx`

La pantalla "Nuevo gasto" (`/expenses/new`) guarda todo lo que el usuario va rellenando en un único `useState<FormState>` (`state`, línea 188) — cada campo del formulario (nombre, tipo, importe, frecuencia...) es, sin excepción, una propiedad de ese objeto, actualizada por su propio campo controlado. Nada se envía mientras tanto; hasta este punto todo vive solo en memoria, en el navegador.

Al enviar el formulario (`<form onSubmit={handleSubmit}>`, línea 293):

```tsx
async function handleSubmit(event: FormEvent) {
  event.preventDefault();
  setSubmitError(null);
  setSubmitting(true);
  try {
    if (id && original) {
      const updated = await updateExpense(Number(id), buildUpdateInput(state, original, remindBeforeCharge ?? false));
      navigate(`/expenses/${updated.id}`);
    } else {
      const created = await createExpense(buildCreateInput(state));
      navigate(`/expenses/${created.id}`);
    }
  } catch (error) {
    setSubmitError(error instanceof ApiError ? (error.detail ?? error.title ?? "No se pudo guardar.") : "No se pudo guardar.");
  } finally {
    setSubmitting(false);
  }
}
```

`event.preventDefault()` es lo primero, siempre — sin él, un `<form>` HTML normal recargaría la página entera al enviarse, perdiendo todo el estado de React de un plumazo. `buildCreateInput(state)` traduce el `FormState` (pensado para que los campos del formulario sean fáciles de editar) a la forma exacta que el backend espera (`ExpenseInput`, ver `api/types.ts`) — son dos formas distintas de los mismos datos, por la misma razón que un DTO es distinto de una entidad de dominio (ver [Concepts.md § DTOs](../Concepts/Concepts.es.md#-dtos-contra-entidades-dos-formas-de-los-mismos-datos)): el formulario puede tener campos a medio rellenar o en un formato cómodo de editar que la API nunca aceptaría tal cual.

### 2. El cliente HTTP — `api/expenses.ts` y `api/client.ts`

```ts
// api/expenses.ts
export function createExpense(input: ExpenseInput) {
  return api.post<RecurringExpenseDetail>("/expenses", input);
}
```

```ts
// api/client.ts
async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await fetch(`${BASE_URL}${path}`, {
    method: options.method ?? (options.form ? "POST" : options.body !== undefined ? "POST" : "GET"),
    headers: options.form ? undefined : { "Content-Type": "application/json" },
    body: options.form ?? (options.body !== undefined ? JSON.stringify(options.body) : undefined),
  });

  if (!response.ok) {
    throw new ApiError(response.status, await parseProblemDetails(response));
  }
  // ...
  return (await response.json()) as T;
}
```

`createExpense` no sabe nada de HTTP — delega en el único punto de todo el frontend que de verdad llama a `fetch` (`request<T>`, en `api/client.ts`). `BASE_URL` es `http://localhost:5166/api` en desarrollo (el puerto del backend, no el 5173 de Vite donde corre el propio frontend — son dos servidores distintos; por eso el backend necesita su política de CORS, ver `Program.cs` en [CodeGuide.es.md](./CodeGuide.es.md)). `JSON.stringify(options.body)` es la línea exacta donde el objeto JavaScript `input` se convierte en el texto JSON que de verdad viaja por la red.

En este punto, la petición sale del navegador de verdad:

```
POST http://localhost:5166/api/expenses
Content-Type: application/json

{"name":"Netflix","kind":"Subscription","intervalCount":1,"intervalUnit":"Month","anchorDate":"2026-12-18","amountMode":"Fixed","amount":14.99}
```

### 3. El backend — `RecurringExpensesController.Create`

A partir de aquí es exactamente el Caso 1 del apartado A) de ["Cómo funciona todo junto"](./CodeGuide.es.md#-cómo-funciona-todo-junto), con el mismo cuerpo real de ejemplo — repetido aquí solo lo esencial, en detalle en ese documento:

1. Kestrel → `UseHostFiltering()` → `UseExceptionHandler()` → el enrutador hace *match* con `RecurringExpensesController.Create`.
2. `[ApiController]` deserializa a `RecurringExpenseCreateRequest`, con los `[EnumDataType(...)]` ya comprobados.
3. Comprobación del modo demo: `SELECT "a"."IsDemo" FROM "AppSettings" AS "a" LIMIT 1`.
4. `new RecurringExpense(...)` (valida, aplica color/icono por defecto) → `Add(...)` → `TrySaveChangesAsync()` → el `INSERT INTO "RecurringExpenses" (...)  RETURNING "Id"` real, con las 29 columnas.
5. Respuesta `201`, con el gasto ya enriquecido por los calculadores de `Calculation/` (`nextChargeDate`, `cycleProgress`, `annualCost`...).

El cuerpo real que vuelve (el mismo que vería `fetch` del lado del navegador):
```json
{"id":1,"name":"Netflix","description":"","kind":"Subscription","status":"Active","intervalCount":1,
 "intervalUnit":"Month","anchorDate":"2026-12-18", ... ,"nextChargeDate":"2027-01-18",
 "cycleProgress":0.29,"annualCost":179.88,"monthlyEquivalent":14.99, ...}
```

### 4. La vuelta — de nuevo en `ExpenseForm.tsx`

`request<T>` ve `response.ok` (el `201` cuenta como éxito) y hace `response.json()` — ese objeto, ya tipado como `RecurringExpenseDetail` en TypeScript (aunque en tiempo de ejecución es solo el JSON de arriba, sin ninguna comprobación real de que encaje con el tipo — TypeScript confía en que `api/types.ts` describe bien lo que el backend manda), es el valor que `await createExpense(...)` devuelve. `const created = await createExpense(...)` lo recibe, y `navigate(`/expenses/${created.id}`)` (react-router) cambia la URL del navegador **sin recargar la página** — una navegación del lado del cliente, donde React decide qué componente montar a continuación según la nueva ruta (`App.tsx`).

### 5. El re-render — `routes/Detail.tsx`

La nueva ruta (`/expenses/1`) hace que `App.tsx` monte `Detail.tsx` en vez de `ExpenseForm.tsx`. `Detail` arranca con `expense: null` y, en su propio `useEffect`, hace una petición **nueva e independiente** — no reutiliza en ningún momento la respuesta que ya llegó en el paso 3:

```tsx
useEffect(() => {
  let cancelled = false;
  getExpense(expenseId).then((data) => {
    if (!cancelled) setExpense(data);
  });
  return () => { cancelled = true; };
}, [expenseId]);
```

Esto dispara un segundo viaje completo, idéntico en mecánica al del paso 2 y 3 pero con `GET /api/expenses/1` en vez de `POST /api/expenses` — en el backend, una única consulta directa (`SELECT ... FROM "RecurringExpenses" AS "r" WHERE "r"."Id" = @p LIMIT 1`, visto también en el Caso 2 del documento de arriba). Cuando esa respuesta llega, `setExpense(data)` actualiza el estado de React, lo que dispara el re-render: `Detail.tsx` deja de mostrar "Cargando…" y monta `SubscriptionCard` (el mismo componente reutilizado de la Cartera de Resumen, ver [Frontend.es.md](./Frontend.es.md)) con los datos reales del gasto recién creado.

**Por qué dos peticiones y no una**: `POST /api/expenses` ya devuelve el gasto completo — técnicamente `ExpenseForm.tsx` *podría* pasarle ese mismo objeto a `Detail` directamente (por ejemplo, por el estado de navegación de react-router) y ahorrarse el segundo viaje. No lo hace: `Detail.tsx` está pensado para funcionar igual sea cual sea el camino por el que se llegue a `/expenses/{id}` (desde el formulario, desde la Cartera, desde un enlace compartido, o recargando la página directamente en esa URL) — y en todos esos casos salvo el primero, no hay ningún dato "ya en memoria" que reutilizar. Pedirlo siempre de nuevo es más código repetido en la superficie, pero una sola fuente de verdad real.

---

## Lo que este recorrido no cubre

- **Errores de red o de validación**: si el `fetch` falla, o el backend responde con un `400`/`409`, `request<T>` lanza un `ApiError` (ver `api/client.ts`) que `ExpenseForm.tsx` captura en su propio `catch` y muestra como `submitError` — no hay ningún reintento automático ni caché; cada envío es un intento nuevo.
- **El modo demo**: si `IsDemo` fuera `true` en el paso 3, el gasto nacería marcado igual (`IsDemo: true`) sin que el frontend tenga que hacer nada distinto — la propagación es enteramente cosa del backend (ver [Demo.es.md](./Demo.es.md)).
- **La importación de extractos y Wallos**: tienen su propio ciclo de peticiones, con una sesión de por medio (`Imports/ImportSessionStore`) en vez de ser un único viaje de ida y vuelta — ver [Import.es.md](./Import.es.md) y [Wallos.es.md](./Wallos.es.md).

---

<p align="center"><sub>Última actualización: 2026-12-27</sub></p>

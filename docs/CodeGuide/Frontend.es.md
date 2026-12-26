# 🔬 Guía de Código — Frontend (`frontend/`)

[← Índice](./CodeGuide.es.md)

El equivalente de esta guía para el frontend — mismo nivel de detalle que las páginas de `backend/`, pero en su propia carpeta (`frontend/`, un proyecto de Node separado, sin nada de .NET). Fase 8, troceada en 9 mini-fases: **A** (cimientos — esta página), **B** a **H** las 7 pantallas del prototipo en el orden del apartado 13, **I** lo mínimo del apartado 12.2. Crece con cada mini-fase siguiente.

---

## Mini-fase A — Cimientos

### Por qué React + Vite + CSS plano + GSAP

Decidido con Manuel tras comparar alternativas (Svelte/SolidJS/Vue/Preact como framework; CSS plano/UnoCSS/vanilla-extract como estilos; Motion One/GSAP/CSS puro como animación): React 19 + Vite 8 + TypeScript 7 + CSS plano + GSAP. Sin Tailwind (los tokens de diseño de `Dashboard.es.md` ya son variables CSS, no utilidades) y sin ninguna capa de abstracción sobre GSAP — la misma filosofía que el backend de evitar dependencias que no hagan falta.

### Estructura de carpetas

```
frontend/
├── src/
│   ├── api/       — cliente tipado contra docs/Api/Api.es.md
│   ├── routes/    — un componente por pantalla (apartado 12/13)
│   ├── styles/    — tokens de diseño, fuentes, reset global
│   ├── App.tsx    — el enrutado
│   ├── main.tsx   — el punto de entrada
│   └── vite-env.d.ts
├── index.html
└── public/favicon.svg
```

### `src/styles/tokens.css`

Variables CSS con los tokens del tema **"medianoche"** (`Dashboard.es.md`, apartado 2) — color, los cuatro colores de gráfico de más a menos gasto, tipografía, layout. Es el único de los cuatro temas documentados ahí que sale en v1; los otros tres ("esmeralda", "burdeos", "marfil") quedan solo como referencia para un posible selector de tema futuro, sin cablear. Todo bajo `:root`, sin ningún `@media (prefers-color-scheme)` — a diferencia de un sitio público, esta app no se adapta al tema del sistema operativo, tiene su propio tema fijo.

### `src/styles/fonts.css`

```css
@import "geist/css/sans.css";
@import "@fontsource-variable/fraunces/standard.css";
```
Las dos tipografías del diseño (Geist para texto normal, Fraunces para cifras grandes/titulares) **autoalojadas** vía paquete npm, no un enlace a Google Fonts como sugiere `Dashboard.es.md` de pasada — el apartado 14 de la especificación exige que la app no haga ninguna petición de red saliente, y un `<link>` a un CDN de fuentes la rompería en el primer pintado de cada pantalla. Dos escollos reales al elegir el import correcto:
- `geist` (paquete oficial, licencia OFL-1.1) expone sus *entry points* de JS (`geist/font/sans`...) pensados para `next/font` de Next.js — no sirven en un Vite normal. Su `package.json` también expone `"./css/*": "./dist/css/*"`, un `@font-face` plano (`font-family: "Geist"`, peso variable 100-900) que sí es compatible con cualquier bundler — es el que se usa aquí.
- `@fontsource-variable/fraunces` ofrece varios subconjuntos de ejes (`wght.css` solo peso, `opsz.css` peso+tamaño óptico, `full.css` todos los ejes incluidos SOFT/WONK...). Se eligió `standard.css` (peso + tamaño óptico, sin SOFT/WONK) — es el subconjunto más simple que cubre lo que pide el diseño, sin cargar ejes que no se van a usar. El paquete registra la familia como `"Fraunces Variable"`, no `"Fraunces"` — de ahí que `tokens.css` use ese nombre exacto en `--font-serif`.

### `src/styles/global.css`

Reset mínimo (`box-sizing: border-box` universal, `margin: 0` en `body`), más tres utilidades compartidas entre pantallas:
- `.tabular-nums` — apartado 5: "cifras siempre con tabular-nums", para que los dígitos no cambien de ancho al animarse (contadores, el anillo de días...).
- `.label` — las etiquetas de sección/campo en mayúsculas del apartado 5 (11-12px, peso 600, tracking ancho, color apagado).
- Un bloqueo de animación bajo `@media (prefers-reduced-motion: reduce)` — red de seguridad para cualquier transición CSS suelta en la app. No sustituye el trabajo fino que exige `Dashboard.es.md` apartado 5 (sin reparto, sin contadores, sin giro) para las animaciones de GSAP — eso lo hará cada componente con su propio `gsap.matchMedia()`, pantalla a pantalla, a partir de la mini-fase B.

### `src/api/` — el cliente tipado

Seis piezas: `types.ts` (las formas JSON, una por cada endpoint/recurso de `Api.es.md`), `client.ts` (el `fetch` propio y el manejo de errores), y un fichero por recurso (`expenses.ts`, `settings.ts`, `summary.ts`, `forecast.ts`, `catalog.ts`, `calendar.ts`, `backup.ts`, `wallos.ts`, `demo.ts`, `imports.ts`) con una función por endpoint, re-exportados todos desde `index.ts`.

```ts
const BASE_URL = import.meta.env.VITE_API_BASE_URL ?? "http://localhost:5166/api";
```
El puerto por defecto (`5166`) es el del perfil `http` de `Properties/launchSettings.json` del backend — así `npm run dev` funciona sin configuración mientras el backend corra con su perfil de desarrollo normal. `VITE_API_BASE_URL` queda como vía de escape (una variable de entorno de Vite, `import.meta.env`) por si hiciera falta apuntar a otro sitio.

```ts
export class ApiError extends Error {
  readonly status: number;
  readonly title: string | undefined;
  readonly detail: string | undefined;
  readonly errors: Record<string, string[]> | undefined;
  ...
}
```
`Api.es.md` ("Notas generales") documenta dos formas de error, las dos JSON: un `ProblemDetails` plano (`{title, status, detail}`, el que escriben a mano los manejadores de excepción) y un `ValidationProblemDetails` con un diccionario `errors` por campo (el que genera solo ASP.NET Core al rechazar un enum no definido). `ApiError` las unifica en una sola clase — `errors` queda `undefined` en el primer caso, poblado en el segundo; quien llame puede mirar cuál de los dos trae sin tener que distinguir el tipo de respuesta primero.

```ts
async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await fetch(`${BASE_URL}${path}`, {
    method: options.method ?? (options.form ? "POST" : options.body !== undefined ? "POST" : "GET"),
    headers: options.form ? undefined : { "Content-Type": "application/json" },
    body: options.form ?? (options.body !== undefined ? JSON.stringify(options.body) : undefined),
  });

  if (!response.ok) {
    throw new ApiError(response.status, await parseProblemDetails(response));
  }

  if (response.status === 204 || response.headers.get("Content-Length") === "0") {
    return undefined as T;
  }

  return (await response.json()) as T;
}
```
El envoltorio único del que salen los cuatro verbos (`api.get`/`post`/`put`/`delete`) y la subida de ficheros (`api.postForm`, que pasa un `FormData` y deja que el navegador ponga su propia cabecera `Content-Type: multipart/form-data` con el `boundary` — por eso `headers` se omite del todo cuando hay `form`, nunca se fuerza JSON encima). `response.ok` es `false` para cualquier `4xx`/`5xx` — ahí se lanza `ApiError` en vez de devolver un cuerpo a medias. El `204 No Content` de los `DELETE` (y de `POST /api/demo`, `POST /api/backup/restore`...) nunca llega a intentar `response.json()` sobre un cuerpo vacío, que lanzaría su propio error de parseo distinto y menos claro.

```ts
export const api = {
  ...
  url: (path: string) => `${BASE_URL}${path}`,
};
```
`api.url` no hace ninguna petición — da la URL absoluta de un endpoint que se descarga directamente (`GET /api/calendar.ics`, `GET /api/backup`) en vez de leerse con `fetch` y JSON, pensado para un enlace `<a href>`/`window.location` desde la pantalla correspondiente (mini-fases por llegar).

`types.ts` es la pieza más larga — un tipo por cada forma de `Api.es.md`, con los nombres de campo calcados del JSON real (verificado contra respuestas reales del backend, no solo contra la documentación: `GET /api/expenses` y `GET /api/summary` se probaron con `curl` al escribir esta mini-fase). Un detalle que rompió al primer intento de compilar: el filtro `status` de `GET /api/expenses` es un `string` en minúsculas (`"active"`/`"paused"`/`"cancelled"`/`"all"`) **distinto** del enum `ExpenseStatus` en PascalCase (`"Active"`/`"Paused"`/`"Cancelled"`) que llevan los campos de la respuesta — `Api.es.md` lo avisa explícitamente ("es un `string` normal... validado a mano, no con `[EnumDataType]`"), de ahí que `ExpenseStatusFilter` sea un tipo aparte, no `ExpenseStatus | "all"`.

Tres escollos reales más, encontrados al empezar la mini-fase B (los tipos de la A se escribieron de memoria sobre `Api.es.md`, que no lista los valores exactos de cada enum — solo ejemplos): `ExpenseKind` llevaba un valor inventado (`"Membership"`) y le faltaban dos reales (`"Tax"`, `"Fee"`) — el enum real está en `Domain/enum/ExpenseKind.cs`, no en la documentación. `AmountMode` solo tenía `"Fixed"`/`"Variable"`, sin `"Approximate"` (el tercer modo, apartado 12.1: "Modo de importe Fijo / Variable / Aproximado" — `EstimatedChargeCalculator.cs` promedia `AmountMin`/`AmountMax` para él). `ChargeSource` tenía valores que no existen en ningún sitio (`"Import"`, `"Wallos"`) en vez de los reales (`"BankImport"`, `"WallosImport"`, `"Demo"`). Los tres se corrigieron contra el código fuente del backend (`Domain/enum/*.cs`), no contra `Api.es.md` — la lección: para una forma que `Api.es.md` no ejemplifica campo por campo, el enum de C# manda. De paso, `UpcomingEvent` ganó los cuatro campos específicos de cada tipo que el ejemplo de `Api.es.md` no mostraba (`currentChargeAmount`, `priceAfterPromo`, `firstChargeAfterTrialAmount`, `earlyCancellationFee` — ver `Calculation/UpcomingEvent.cs`), necesarios para "Lo que vence pronto" (mini-fase B1, debajo).

### `src/routes/` y `src/App.tsx`

Un componente por pantalla, todos con el mismo esqueleto mínimo por ahora (una etiqueta `.label` con el nombre en español del apartado 12/13, un `<h1>` con el nombre en inglés del fichero) — se rellenan de verdad en las mini-fases B a H, en ese mismo orden. `App.tsx` monta el enrutado con `react-router` 7 (el paquete unificado — ya no hace falta `react-router-dom` aparte desde la v7):

```tsx
<Routes>
  <Route path="/" element={<Summary />} />
  <Route path="/welcome" element={<Welcome />} />
  <Route path="/expenses/new" element={<ExpenseForm />} />
  <Route path="/expenses/:id" element={<Detail />} />
  <Route path="/expenses/:id/edit" element={<ExpenseForm />} />
  <Route path="/forecast" element={<Forecast />} />
  <Route path="/import" element={<Import />} />
  <Route path="/snapshot" element={<Snapshot />} />
</Routes>
```
`Resumen` vive en `/` (es el panel principal, apartado 5.7) y `ExpenseForm` sirve tanto para crear (`/expenses/new`) como para editar (`/expenses/:id/edit`) — un único componente con dos rutas, en vez de duplicarlo, porque el formulario es el mismo con o sin datos precargados (mini-fase D lo resuelve de verdad). `main.tsx` envuelve `<App />` en `<BrowserRouter>` y, antes que nada, importa `./styles/global.css` — el único punto de entrada de todo el CSS de la app (que a su vez importa `fonts.css` y `tokens.css`).

### CORS en el backend

El único cambio fuera de `frontend/`: `Program.cs` gana una política de CORS con nombre, activa solo en `Development`, restringida al origen del servidor de desarrollo de Vite (`http://localhost:5173`) — aplazada desde la Fase 0 a propósito ("CORS se aplaza a la Fase 8, cuando exista un frontend real contra el que configurarla"). Detalle línea a línea en [CodeGuide.es.md § `Program.cs`, línea a línea](./CodeGuide.es.md#-programcs-línea-a-línea).

### Verificación de esta mini-fase

Sin herramienta de automatización de navegador disponible en este entorno, así que la verificación fue: `npm run build` (compila TypeScript y empaqueta con Vite, sin errores — las dos fuentes quedan como ficheros `.woff2` locales en `dist/assets/`, nunca una URL externa), `npm run dev` arrancando de verdad y sirviendo `index.html` con `lang="es"` y el título correcto, y una comprobación de CORS con `curl -X OPTIONS` contra el backend real: una petición *preflight* con `Origin: http://localhost:5173` recibe `Access-Control-Allow-Origin: http://localhost:5173`; la misma petición con un origen cualquiera no la recibe. Pendiente verificar visualmente en un navegador de verdad cuando haya algo que mirar (a partir de la mini-fase B).

---

## Mini-fase B — Pantalla Resumen

`Dashboard.es.md` entera, adaptada con los cambios del apartado 12.3 (Gasto en vez de Suscripción, "Por tipo de gasto" en vez de "Por categoría"...). Dividida en 3 sub-pasos: B1 (cimientos de la pantalla — esta sección), B2 (gráfico de dos anillos), B3 (cartera de tarjetas).

### B1 — Cimientos de la pantalla

### `lib/format.ts`

```ts
const amountFormatter = new Intl.NumberFormat("de-DE", {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

export function formatAmount(amount: number): string {
  return amountFormatter.format(amount);
}

export function formatCurrency(amount: number, options: { estimate?: boolean } = {}): string {
  const prefix = options.estimate ? "≈ " : "";
  return `${prefix}${formatAmount(amount)} €`;
}
```
`Dashboard.es.md` §2 ya avisaba de esto: `Intl.NumberFormat('es-ES', ...)` no pone el punto de miles en números de cuatro cifras — comprobado en Node, `1945.20` sale como `"1945,20"`, no `"1.945,20"`. `de-DE` usa exactamente los mismos caracteres de agrupación/decimal que un lector español espera (punto de miles, coma decimal), así que se formatea con ese locale y se añade ` €` a mano — nunca `style: "currency"`, que con `de-DE` pondría el símbolo pegado al número sin espacio, en el sitio equivocado. `formatAmount` (sin `€`) es la que usa `AnimatedAmount` por dentro, porque el diseño pide el símbolo `€` aparte, en su propio tamaño/color (ver `TotalAmount` más abajo); `formatCurrency` (con `€`, y el prefijo `≈` del apartado 12.3 para importes estimados) es la que usan los textos sueltos. El prefijo `≈` todavía no se usa en ningún sitio de B1 — llega con la cartera en B3, donde sí hay importes `Variable`/`Approximate`.

```ts
const shortDateFormatter = new Intl.DateTimeFormat("es-ES", {
  weekday: "short",
  day: "numeric",
  month: "short",
});

export function formatShortDate(isoDate: string): string {
  const date = new Date(`${isoDate}T00:00:00`);
  const parts = shortDateFormatter.formatToParts(date);
  const byType = Object.fromEntries(parts.map((part) => [part.type, part.value]));
  return `${byType.weekday} ${byType.day} ${byType.month}`;
}
```
`Intl.DateTimeFormat('es-ES', ...).format()` directo da `"mié, 18 nov"` (con coma tras el día de la semana) — comprobado en Node. El diseño pide `"mié 18 nov"`, sin coma, así que se arma a mano con `formatToParts` en vez de con `.format()`. `new Date(isoDate + "T00:00:00")` en vez de `new Date(isoDate)` a secas: una fecha `"2026-11-18"` sin hora, interpretada en UTC por el constructor de `Date`, mostraría el día anterior en cualquier huso horario al oeste de UTC — añadiendo una hora local explícita (medianoche) se evita ese desfase. Esta función todavía no se usa en ningún sitio de B1 (`UpcomingEventsList` solo muestra `daysLeft`, no la fecha) — está lista para la cartera (B3) y para Detalle/Previsión.

### `lib/easing.ts`

```ts
function cubicBezierEase(name: string, x1: number, y1: number, x2: number, y2: number): string {
  CustomEase.create(name, `M0,0,C${x1},${y1},${x2},${y2},1,1`);
  return name;
}

export const EASE_TOGGLE = cubicBezierEase("sm-toggle", 0.3, 1.4, 0.45, 1);
export const EASE_CARD_FLIP = cubicBezierEase("sm-card-flip", 0.3, 1.25, 0.45, 1);
export const EASE_WALLET_HOVER = cubicBezierEase("sm-wallet-hover", 0.3, 1.35, 0.45, 1);
```
`Dashboard.es.md` da sus curvas de movimiento como `cubic-bezier(x1,y1,x2,y2)` de CSS — GSAP no entiende esa sintaxis directamente, pero sí entiende una curva de Bézier cúbica descrita como trazado SVG (`CustomEase`, un plugin que viene con el propio paquete `gsap` desde que Webflow liberó en 2024/2025 todos los plugins que antes requerían suscripción de pago). Un `cubic-bezier` de CSS **es**, matemáticamente, una curva de Bézier cúbica de `(0,0)` a `(1,1)` con esos dos puntos de control — por eso el trazado `"M0,0,C{x1},{y1},{x2},{y2},1,1"` reproduce la curva exacta, no una aproximación. `CustomEase.create` registra la curva en un registro global de GSAP bajo `name` y devuelve ese mismo string, así que `gsap.to(el, { ease: EASE_TOGGLE })` funciona directamente. Las tres curvas de esta mini-fase son las de §4.2 (interruptor), §5 (giro de tarjeta) y §4.6 (cartera al pasar el ratón) — las dos últimas todavía sin usar hasta B3.

### `lib/upcomingEvents.ts`

```ts
export function describeUpcomingEvent(event: UpcomingEvent): UpcomingEventText {
  switch (event.type) {
    case "CancellationDeadline": { ... }
    case "PromoEnd": { ... }
    case "TrialEnd": { ... }
    case "CommitmentEnd": { ... }
  }
}
```
Los cuatro textos exactos del apartado 5.5 ("Seguro de hogar · fecha límite de baja" / "Preaviso de 1 mes"...) — la especificación dice "las compone el frontend", así que esta es la única función que lo hace, pensada para reutilizarse también en el panel de fecha límite de Detalle (mini-fase C) y no solo aquí. Dos casos sin ejemplo exacto en la especificación, resueltos con el criterio más simple y documentado en el propio código: `PromoEnd` sin `priceAfterPromo` (puede ser `null`, apartado 5.5) cae a "Termina la promoción de X € al mes" en vez del "Pasa de X € a Y €" con dos cifras; `CommitmentEnd` con `earlyCancellationFee` nulo o cero da "Sin penalización desde hoy" (el único ejemplo que da la especificación), y con una penalización real da "Penalización de X € si cancelas antes" (sin ejemplo en la especificación, inventado con el mismo tono). La pluralización de `noticeUnit` ("1 mes" vs "2 meses") es una tabla de dos formas por unidad, no una regla general — el español solo tiene singular/plural, así que no hace falta nada más fino.

### `components/Header.tsx`, `components/PeriodToggle.tsx`, `components/AnimatedAmount.tsx`

Los tres en `src/components/`, no en `src/routes/summary/`, a propósito: ya son reutilizables desde cualquier otra pantalla sin cambios (`Header` lo necesitarán todas las pantallas con navegación; `PeriodToggle`/`AnimatedAmount` los reutilizará como mínimo Detalle, apartado 12.1).

`Header` usa `NavLink` de `react-router` (no `Link`) para Resumen/Previsión, con una función de `className` que compara `isActive` — así el enlace activo (`styles.navLinkActive`, color `text`) y el inactivo (`styles.navLink`, color `muted`) nunca se desincronizan de la ruta real. Sin enlaces "Suscripciones"/"Categorías" (apartado 12.3: esas pantallas no existen en esta app). El botón "Nuevo gasto" es un `Link` normal a `/expenses/new` con la pinta de botón `pill` del diseño — no un `<button>`, porque de verdad navega.

`PeriodToggle` anima la píldora con GSAP, no con una transición CSS de `left`/`transform`: un `gsap.to(pill, { x, duration: 0.55, ease: EASE_TOGGLE })` sobre el primer render usa `gsap.set` en vez de animar (si no, la píldora "entraría deslizándose" la primera vez que se pinta la pantalla, antes de que el usuario haya tocado nada) — controlado con un `useRef(true)`/`isFirstRender` que se apaga tras el primer efecto. `prefers-reduced-motion` también usa `gsap.set` en vez de `gsap.to`, consultado directamente con `window.matchMedia(...).matches` en el momento del efecto (no con `gsap.matchMedia()`, que sí se usará en B3 para comportamientos de reducción de movimiento más complejos que un simple salto al valor final).

```tsx
const setRef = (el: HTMLSpanElement | null) => {
  elRef.current = el;
  if (el && !el.textContent) {
    el.textContent = formatAmount(previousValue.current);
  }
};
// ...
return <span ref={setRef} className="tabular-nums" />;
```
`AnimatedAmount` fue el único de los tres que falló al primer intento: `oxlint` avisó ("Cannot access refs during render") porque el `<span>` llevaba `{formatAmount(previousValue.current)}` como hijo de JSX — leer un `ref.current` dentro del cuerpo de `render` para decidir qué pintar es exactamente el patrón que ese aviso existe para detectar, y además es un error real, no solo de estilo: si algo fuera de este componente provocara un re-render mientras GSAP está a mitad de una cuenta (el `<span>` tiene su texto mutado directamente, fuera del control de React), React reconciliaría ese hijo JSX contra su propio árbol virtual y podría pisar el texto que GSAP acababa de escribir. La solución fue sacar el texto de JSX del todo: el `<span>` se renderiza siempre vacío, y es un **ref de callback** (no un `useEffect`) quien escribe el primer valor, de forma síncrona, en el momento en que React monta el nodo en el DOM — antes de la primera pintura, así que no hay parpadeo de contenido vacío. Como React nunca le da hijos JSX a ese `<span>`, su árbol virtual nunca tiene nada que reconciliar ahí, y los cambios de texto que GSAP hace cuadro a cuadro (`onUpdate`) quedan completamente fuera del alcance de React — tal cual pedía la nota de rendimiento de `Dashboard.es.md` §8 ("el prototipo original usa estado de React por simplicidad de su propio runtime, pero en React eso sería un cuello de botella de rendimiento innecesario").

### `routes/Summary.tsx` y `routes/summary/`

`Summary.tsx` pide `GET /api/summary` una vez al montar (`useEffect` con una bandera `cancelled`, sin ninguna librería de *data fetching* — con una sola llamada por pantalla no hace falta nada más que `useState`/`useEffect`; se añadirá algo más si una pantalla futura necesita de verdad deduplicar o cachear peticiones) y guarda el resultado entero en estado; el interruptor de periodo es estado local de la pantalla (`period`), igual que dice `Dashboard.es.md` §4.2 ("es estado global de la pantalla"). El total grande sí sigue al periodo (`monthlyTotal`/`annualTotal`); los tres datos (`SummaryStats`) y "Lo que vence pronto" (`UpcomingEventsList`) no — el apartado 12.1 los lista como datos fijos, no como parte del interruptor, a diferencia de lo que hacía el diseño viejo con sus "tres datos" (que si giraban con el periodo). `UpcomingEventsList` se oculta entera si `summary.upcomingEvents` está vacío — un estado sin diseño explícito (apartado 6 de `Dashboard.es.md` lo deja "pendiente de definir al construir"), resuelto con el criterio más simple posible hasta que haya un diseño real que diga lo contrario. El gráfico de dos anillos y la cartera quedan como huecos vacíos en el layout (`<section className={styles.right} />`) hasta B2/B3.

### Verificación de B1

Misma limitación que la mini-fase A (sin automatización de navegador): `npm run build` y `npm run lint` limpios (el aviso de `AnimatedAmount` de arriba, corregido antes de darlo por bueno), `npm run dev` sirviendo la pantalla de verdad, y una comprobación módulo a módulo con `curl` de que Vite transforma sin error cada fichero nuevo (`Summary.tsx`, los `.module.css`, `lib/easing.ts` resolviendo `gsap`/`gsap/CustomEase` contra el caché de dependencias de Vite). Sin verificación visual real en un navegador — queda pendiente, igual que en A.

---

<p align="center"><sub>Última actualización: 2026-12-25 (Fase 8, mini-fase B1)</sub></p>

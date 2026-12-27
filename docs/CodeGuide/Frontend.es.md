# 🔬 Guía de Código — Frontend (`frontend/`)

[← Índice](./CodeGuide.es.md)

El equivalente de esta guía para el frontend — mismo nivel de detalle que las páginas de `backend/`, pero en su propia carpeta (`frontend/`, un proyecto de Node separado, sin nada de .NET). Fase 8, troceada en 9 mini-fases: **A** (cimientos — esta página), **B** a **H** las 7 pantallas del prototipo en el orden del apartado 13, **I** lo mínimo del apartado 12.2 — completa. Cómo una acción en estas pantallas llega hasta el backend de arriba, con un ejemplo real de principio a fin, está en [Interaccion.es.md](./Interaccion.es.md).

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

### B2 — Gráfico "Por tipo de gasto"

### `lib/colors.ts`

```ts
const BASE_CHART_COLORS: Rgb[] = [
  [238, 242, 248],
  [201, 211, 226],
  [148, 162, 184],
  [95, 110, 134],
];

export function chartPalette(count: number): Rgb[] {
  if (count <= 0) return [];
  if (count <= BASE_CHART_COLORS.length) {
    return BASE_CHART_COLORS.slice(0, count);
  }
  return Array.from({ length: count }, (_, i) => sampleBaseGradient(i / (count - 1)));
}
```
`Dashboard.es.md` §4.5 deja una decisión explícitamente sin tomar: los 4 colores del tema no alcanzan si hay más de 4 tipos de gasto con importe — y con 7 valores reales de `ExpenseKind` (`Subscription`/`Utility`/`Insurance`/`Tax`/`Fee`/`Loan`/`Other`), eso puede pasar de verdad. Resuelto así: con 4 tipos o menos (el caso normal), se usan los 4 colores exactos del diseño, tal cual — `chartPalette(4)` es pixel-idéntico al token. Con más, se toman `count` puntos igual de espaciados a lo largo del mismo degradado claro-a-oscuro que esos 4 colores ya trazan (`sampleBaseGradient`, interpolación lineal tramo a tramo entre los 4 puntos de control) — así "más claro = más gasto" se mantiene cierto sea cual sea el número de tipos, en vez de ciclar la paleta (que rompería esa lectura) o agrupar en una porción "Otras" (que escondería información real que si cabe mostrar). `lighten` hace el aclarado progresivo del anillo exterior (apartado 4.5: "cada suscripción usa el color de su categoría aclarado progresivamente") mezclando hacia blanco en RGB — `amount` en `[0,1]`, `0` devuelve el color sin cambios.

### `lib/donutGeometry.ts`

```ts
function polarToCartesian(cx: number, cy: number, r: number, angleDeg: number): Point {
  const angleRad = (angleDeg * Math.PI) / 180;
  return { x: cx + r * Math.sin(angleRad), y: cy - r * Math.cos(angleRad) };
}
```
0° es las 12 en punto, creciendo en sentido horario (`sin`/`-cos` en vez del `cos`/`sin` matemático habitual, que empezaría a las 3) — tal cual pide el apartado 4.5.

```ts
export function arcSlicePath(cx, cy, innerR, outerR, startAngle, endAngle): string {
  const span = Math.min(endAngle - startAngle, 359.99);
  ...
  return [`M ...`, `A ${outerR} ${outerR} 0 ${largeArc} 1 ...`, `L ...`, `A ${innerR} ${innerR} 0 ${largeArc} 0 ...`, "Z"].join(" ");
}
```
Una porción de anillo (no de círculo completo) como un único `path` cerrado: sale por el radio exterior, entra por el radio interior, y vuelve — la receta estándar de un "donut slice" en SVG. El tope a `359.99°` evita el caso degenerado de un solo tipo con el 100 % del gasto: un arco de 360° exactos con un único comando `A` no se puede describir (el punto de inicio y el de fin coinciden), así que se deja una fracción de grado sin dibujar en vez de partir el arco en dos mitades.

```ts
export function computeSlices(amounts, gapDeg, rangeStart = 0, rangeEnd = 360): SliceAngles[] {
  const total = amounts.reduce((sum, amount) => sum + amount, 0);
  const rangeSpan = rangeEnd - rangeStart;
  ...
  let angle = rangeStart;
  return amounts.map((amount) => {
    const span = (amount / total) * rangeSpan;
    const start = angle + gapDeg / 2;
    const end = Math.max(start, angle + span - gapDeg / 2);
    angle += span;
    return { start, end };
  });
}
```
Una sola función sirve para los dos anillos: el interior la llama con el rango por defecto (0°-360°, un tipo de gasto ocupa su porción proporcional del círculo completo); el exterior la llama con `rangeStart`/`rangeEnd` igual al rango exacto que ya ocupa la porción interior de ese tipo (`CategorySunburst.tsx` se lo pasa), así las subporciones de sus gastos quedan alineadas con la porción de su tipo, tal cual pide el apartado 4.5. El hueco entre porciones (`gapDeg`, ≈0,8° interior/≈0,6° exterior) se resta repartido a ambos lados de cada porción, no añadido aparte — por eso la suma total de ángulos de un anillo es `360 − N × gapDeg`, no 360 exactos. `Math.max(start, ...)` evita que una porción casi sin gasto frente a huecos relativamente grandes termine con `end < start` (un caso límite sin pulir del todo, pero que no rompe nada: simplemente esa porción saldría invisible, igual que si tuviera gasto cero).

### `routes/summary/CategorySunburst.tsx`

Anillo interior: una porción `<path>` por elemento de `byKind` (ya viene ordenado de mayor a menor gasto por el backend — `ExpensesSummaryCalculator.cs` hace `OrderByDescending` tanto de los tipos como de los gastos dentro de cada tipo, así que el frontend no reordena nada). Anillo exterior: por cada tipo, sus propios `expenses` subdivididos dentro del rango angular de la porción interior de ese tipo, con el color de ese tipo aclarado más cuanto más atrás esté el gasto en la lista (el primero, el de más gasto, sale con el color exacto de su tipo; el último, el más aclarado — `expenseIndex / (length - 1) * 0.6`, tope del 60 % hacia blanco para que nunca llegue a blanco puro).

```tsx
function isDimmed(target: Highlight): boolean {
  if (!highlight) return false;
  if (highlight.type === "kind") return highlight.kindIndex !== target.kindIndex;
  if (target.type === "kind") return true;
  return highlight.kindIndex !== target.kindIndex || highlight.expenseIndex !== target.expenseIndex;
}
```
El apartado 4.5 describe dos comportamientos de resaltado con palabras ligeramente distintas que hay que conciliar: pasar el ratón por "una porción" baja el resto al ≈20 % — leído literalmente, solo esa porción exacta debería quedar a opacidad plena. Pero pasar el ratón por una fila de la leyenda "resalta esa **categoría**" — toda ella, no una porción suelta. La lectura que concilia las dos frases, implementada aquí: pasar el ratón por la porción **interior** de un tipo (o por su fila de leyenda) resalta el tipo entero — su porción interior y todas las subporciones de sus gastos en el anillo exterior; pasar el ratón por una subporción **exterior** concreta resalta solo esa, dejando atenuada incluso la porción interior de su propio tipo. `isDimmed` es la única función que decide esto, reutilizada igual para las porciones del SVG y para las filas de la leyenda (con una opacidad de atenuación distinta — 20 % en el gráfico, 50 % en la leyenda, porque el texto de la leyenda necesita seguir siendo legible).

```tsx
const centerContent = (() => {
  if (!highlight) {
    return { label: "Total", amount: total, subtitle: period === "month" ? "al mes" : "al año" };
  }
  const kind = byKind[highlight.kindIndex];
  if (highlight.type === "kind") {
    const amount = kindAmount(kind);
    const percent = total > 0 ? (amount / total) * 100 : 0;
    return { label: kindLabel(kind.kind), amount, subtitle: formatPercent(percent) };
  }
  const expense = kind.expenses[highlight.expenseIndex];
  ...
  return { label: expense.name, amount, subtitle: `${formatPercent(percent)} · ${kindLabel(kind.kind)}` };
})();
```
Las tres líneas del centro (etiqueta/importe/subtítulo, apartado 4.5) cambian de sentido según qué se esté mirando: sin nada resaltado, es "TOTAL" / el total / "al mes"-"al año"; con un tipo resaltado, su nombre / su importe / su porcentaje; con un gasto concreto resaltado (anillo exterior), su nombre / su importe / su porcentaje **más su tipo** ("12,4 % · Suscripción") — el "también su categoría" que pide el apartado 4.5 para el anillo exterior.

```tsx
const timeline = gsap.timeline();
timeline.fromTo(group, { rotate: -70, scale: 0.82, transformOrigin: "50% 50%" }, { rotate: 0, scale: 1, duration: 1.6, ease: "power3.out" });
timeline.fromTo(slices, { opacity: 0 }, { opacity: 1, duration: 0.5, ease: "power2.out", stagger: 0.02 }, 0);
```
El giro+escala del grupo entero es literal (apartado 4.5: "el gráfico rota de −70° a 0° y escala de 0,82 a 1"). Lo que **no** es literal: "las porciones crecen desde 0° en 1,6 s" pide animar el barrido angular de cada porción, cuadro a cuadro, desde 0° de ancho hasta su ancho final — technicalmente posible regenerando el atributo `d` del `path` en cada frame de un tween numérico (el ángulo final como valor animado, recalculando `arcSlicePath` en el callback `onUpdate`), pero es una pieza de más riesgo y complejidad para una entrada que, en la práctica, se ve una sola vez al cargar la pantalla. Se sustituyó por un desvanecido con un pequeño desfase entre porciones (`stagger: 0.02`) — se percibe igualmente como "el gráfico se va construyendo", sin la geometría animada cuadro a cuadro. Decisión consciente, no un olvido; si en algún momento se quiere el barrido literal, el sitio donde cambiarlo es este mismo bloque.

Sin diseño propio para la cartera vacía de tipos (cuando no hay ningún gasto activo y completo): la sección entera se oculta (`if (byKind.length === 0) return null`), mismo criterio que `UpcomingEventsList` en B1.

### Verificación de B2

Además de `npm run build`/`lint` limpios: la lógica de ángulos/colores se verificó aparte, con datos reales. Se crearon 5 gastos de prueba contra el backend en marcha (vía `curl -X POST /api/expenses`: 2 suscripciones, 1 suministro, 1 seguro, 1 impuesto — 4 tipos, uno de ellos con 2 gastos) y se leyó `GET /api/summary` para tener un `byKind` real. Con ese `byKind`, un script de Node (`node --experimental-strip-types`, soporte nativo de Node 22 para despojar tipos sin transpilar) ejecutó las funciones reales de `colors.ts`/`donutGeometry.ts` — no una reimplementación aparte — y confirmó: la suma de ángulos de cada anillo da exactamente `360 − N × gapDeg`; cada subporción del anillo exterior cae dentro del rango de su tipo; el primer gasto de un tipo con varios sale con el color exacto del tipo y el segundo sale aclarado; el `path` de una porción de muestra no tiene ningún `NaN`. Los 5 gastos de prueba se borraron (`DELETE /api/expenses/{id}`, los 5 con `204`) y se confirmó que `GET /api/summary` vuelve a dar `byKind: []` — la base de datos de desarrollo queda exactamente como estaba antes de esta verificación. Sigue sin haber comprobación visual en un navegador real.

## Mini-fase B3 — Cartera de tarjetas

Con ella se cierra la mini-fase B entera (la pantalla Resumen completa).

### `lib/cycle.ts`

```ts
function activeMonthsRangeLabel(mask: number): string | null {
  const isActive = (month: number) => (mask & (1 << (((month % 12) + 12) % 12))) !== 0;
  const activeCount = Array.from({ length: 12 }, (_, m) => m).filter(isActive).length;
  if (activeCount === 0 || activeCount === 12) return null;

  const runStarts = Array.from({ length: 12 }, (_, m) => m).filter((m) => isActive(m) && !isActive(m - 1));
  if (runStarts.length !== 1) return null;

  const start = runStarts[0];
  let end = start;
  while (isActive(end + 1)) end = (end + 1) % 12;

  return `${MONTH_ABBR[start]}–${MONTH_ABBR[end]}`;
}
```
`ActiveMonths` viaja por la API como el bitmask crudo (`int?`, bit 0 = enero — `Domain/Entities/RecurringExpense.cs`/`OccurrenceMath.cs`), **no** como una lista de meses. Esto se descubrió — y se corrigió — al construir esta mini-fase: `types.ts` tenía `activeMonths: number[] | null` en cuatro sitios distintos (`RecurringExpense`, `CatalogItem`, `Detection.activeMonthsSuggestion`, `CommitDetection`) desde la mini-fase A, nunca puesto a prueba contra un valor real hasta ahora. Los cuatro se corrigieron a `number | null`, contra el DTO real del backend, no contra ningún ejemplo de `Api.es.md` (que nunca muestra `activeMonths` con un valor — solo `null`).

`activeMonthsRangeLabel` solo reconoce la forma que pide el ejemplo del apartado 12.3 ("sep–jun"): un único tramo contiguo de meses activos, permitiendo que envuelva el cambio de año (diciembre→enero). La detección: cuenta cuántos meses "empiezan un tramo" (activos con el mes anterior inactivo) — si hay exactamente uno, los meses activos forman un solo tramo contiguo y se puede expresar como "primero–último"; si hay cero, doce, o más de uno, se devuelve `null` y `cycleLabel` cae al resto de reglas (día/semana/mes/año según `IntervalUnit`/`IntervalCount`).

```ts
export function chargesPerYearDetail(expense: ChargesPerYearInfo): string {
  if (expense.chargesPerYear <= 1) {
    return expense.nextChargeDate ? `1 cargo · ${formatShortDate(expense.nextChargeDate)}` : "1 cargo";
  }
  return `${expense.chargesPerYear} cargos de ${formatCurrency(expense.nextChargeAmount, { estimate: expense.isEstimate })}`;
}
```
El reverso de la tarjeta (apartado 12.3): `chargesPerYear` y `nextChargeAmount` vienen ya calculados por la API — ninguna fórmula propia aquí, solo elegir el texto correcto. `chargesPerYear <= 1` (en la práctica, siempre `1` para algo que cobra una vez al año) usa el formato de fecha; cualquier otro valor usa el formato de recuento, con `≈` cuando `isEstimate` es verdadero (gastos `Variable`/`Approximate`).

### `lib/engraving.ts` y `lib/cardBackground.ts`

```ts
const ENGRAVING_BY_KIND: Record<ExpenseKind, EngravingPattern> = {
  Subscription: "circles", Utility: "arcs", Insurance: "rays",
  Fee: "rays", Tax: "diamonds", Loan: "diamonds", Other: "arcs",
};
```
La tabla exacta del apartado 12.3 (el grabado pasa de ser por categoría a ser por tipo). Los cuatro patrones (círculos/arcos concéntricos desde una esquina, rayos desde una esquina, rombos cruzados) se construyen con gradientes CSS (`repeating-radial-gradient`, `repeating-conic-gradient`, dos `repeating-linear-gradient` cruzados a ±45°) en vez de con SVG dibujado a mano — los cuatro son, mirados de cerca, gradientes que se repiten, y un gradiente no necesita verificación visual para confiar en que es matemáticamente correcto (una ventaja real dado que este entorno no tiene forma de comprobar el resultado en un navegador).

`cardBackground.ts` apila las 5 capas del apartado 4.7 en un único `background-image` (el grabado, el oscurecido inferior, las tres "ondas" del acento como `radial-gradient` elípticos fuera del borde derecho, el velo horizontal, y `var(--gradient-card-base)`) — el orden de la lista importa: CSS pinta la primera imagen de la lista **encima**, que es exactamente el orden "de arriba abajo en capas" que da la especificación.

### `lib/icons.tsx`

24 iconos de línea (trazo 1,8px, `viewBox` 24×24), uno por cada valor que admite de verdad `RecurringExpense.ValidIcons` (el conjunto real tiene 24 iconos, no los 8 del diseño original de `Dashboard.es.md` — la lista creció con el catálogo real de 33 servicios de la Fase 3). Dibujados a mano con primitivas SVG simples (círculos, rectángulos, un puñado de `path`), no un paquete de iconos de terceros — mismo criterio que el resto del proyecto de no traer una dependencia para algo que se puede escribir directamente, y evita cualquier duda de licencia sobre un paquete de iconos de verdad.

### `routes/summary/DaysRing.tsx`

```tsx
const tween = gsap.fromTo(
  arc,
  { strokeDashoffset: CIRCUMFERENCE },
  { strokeDashoffset: CIRCUMFERENCE * (1 - progress), duration: 0.9, ease: "power2.out" },
);
```
El anillo de días (apartado 4.7, con `progress` = `cycleProgress` real de la API, apartado 12.3 — nunca recalculado en el frontend, el backend ya aplica el suelo del 4 %, `ChargeCycleCalculator.cs`). Un círculo con trazo, no un `path` de arco como las porciones del donut de B2: aquí solo hay un valor continuo (cuánto se ha llenado), no categorías que necesiten límites exactos entre porciones, así que la técnica estándar de `stroke-dasharray`/`stroke-dashoffset` (dasharray fijo en la circunferencia entera, dashoffset de la circunferencia completa —nada visible— hasta `circunferencia × (1 − progreso)` —el arco final—) es más simple y igual de correcta. `transform="rotate(-90 ...)"` mueve el punto de inicio del trazo (por defecto, las 3 en punto) a las 12, para que "empiece a las 12 y gire en sentido horario" salga cierto sin matemática de ángulos propia.

### `routes/summary/SubscriptionCard.tsx`

Tres capas anidadas, tal cual pide el apartado 8 ("separar en capas anidadas la animación de entrada, la inclinación por ratón y el giro, para que no se pisen las transformaciones"):

```tsx
<button className={styles.outer} ...>          {/* perspective */}
  <div ref={tiltRef} className={styles.tilt}>  {/* inclinación por ratón, escrita al DOM directamente */}
    <div ref={innerRef} className={styles.inner}> {/* preserve-3d + el giro de 180°, animado por GSAP */}
      <div className={styles.face + front}>...</div>
      <div className={styles.face + back}>...</div>
    </div>
  </div>
</button>
```
Las tres transformaciones viven en tres elementos `transform` distintos — si la inclinación y el giro compartieran un mismo elemento, cada actualización de uno pisaría al otro (exactamente el problema que el apartado 8 señala). `handleMouseMove` escribe `tiltRef.current.style.transform` y las variables CSS `--mx`/`--my` directamente, sin pasar por estado de React — igual que `AnimatedAmount` en B1, por la misma razón de rendimiento (decenas de eventos `mousemove` por segundo no deberían disparar un re-render de React cada vez).

```tsx
const justClickedRef = useRef(false);

function handleClick() {
  justClickedRef.current = true;
  onToggleFlip(expense.id);
}

useEffect(() => {
  const delay = justClickedRef.current ? 0 : staggerDelay;
  justClickedRef.current = false;
  // ...gsap.to(inner, { rotateY: flipped ? 180 : 0, duration: 0.85, delay, ease: EASE_CARD_FLIP })
}, [flipped, staggerDelay]);
```
El apartado 5 da dos reglas que al principio parecen necesitar seguimiento de estado complicado: la regla de la cara visible (`girada = (periodo === 'year') XOR (tarjeta pulsada)`) y "cambiar periodo... anula cualquier giro individual". Juntas, se simplifican solas: si cambiar de periodo borra todas las anulaciones individuales (en `Wallet.tsx`, más abajo), entonces **todas** las tarjetas terminan mostrando la misma cara (la que toque según el periodo nuevo) — el único trabajo de la cascada es hacer que no todas lleguen ahí **a la vez**, no decidir caras distintas por tarjeta. Así que cada tarjeta solo necesita saber "¿a qué cara voy?" (`flipped`, se lo dice `Wallet`) y "¿con qué retraso?" — y el retraso depende de si el cambio lo disparó un click en **esta misma tarjeta** (sin retardo, apartado 5: "el click solo gira la tarjeta") o la cascada del periodo (con el desfase de 60 ms que le toque por su posición). `justClickedRef` es la forma más simple de distinguir las dos causas sin tener que inventar un sistema de eventos: el controlador de clic lo marca a `true` de forma síncrona, justo antes de avisar al padre; cuando el efecto reacciona al nuevo valor de `flipped`, lee el ref, decide el retraso, y lo vuelve a poner a `false`.

### `routes/summary/Wallet.tsx`

```tsx
const [previousPeriod, setPreviousPeriod] = useState(period);
if (period !== previousPeriod) {
  setPreviousPeriod(period);
  setClickedIds(new Set());
}
```
Esto reemplaza un primer intento con `useEffect(() => setClickedIds(new Set()), [period])`, que `oxlint` marcó con un aviso real (`react(set-state-in-effect)`): un efecto que solo existe para poner un estado a partir de que cambió una prop es exactamente el patrón "ajustar estado cuando cambia una prop" que la propia documentación de React recomienda resolver ajustando el estado **durante el render** (como aquí), no en un efecto — un efecto habría confirmado un render de más (con las anulaciones todavía puestas) antes de que el reinicio surtiera efecto.

El resto de `Wallet.tsx` son dos mecánicas independientes del giro: el "asomo" al pasar el ratón (apartado 4.6 — anima `top` de cada tarjeta y de las de debajo con `EASE_WALLET_HOVER`, la curva de B1 que hasta ahora no se usaba) y el reparto de entrada al cargar (apartado 5 — `gsap.from` con `stagger: { from: "end" }`, empezando por el fondo de la pila). Los gastos incompletos (`isIncomplete: true`, sin `nextChargeDate`/`cycleProgress` reales) se filtran en `Summary.tsx` antes de llegar aquí — no tienen los datos que una tarjeta necesita, y además la especificación les da su propio aviso aparte (apartado 12.2, "Tienes 2 gastos sin completar"), todavía sin construir (mini-fase I).

### Verificación de B3

Además de `npm run build`/`lint` limpios (el aviso de `set-state-in-effect` de arriba, corregido antes de darlo por bueno): se crearon 4 gastos de prueba contra el backend en marcha — uno mensual (Netflix), uno anual (Seguro de hogar), uno bimestral con `AmountMode.Approximate` (para probar el prefijo `≈`), y uno con `activeMonths` cubriendo septiembre-junio (`3903`, el bitmask real) — y se leyó `GET /api/expenses?status=active` para confirmar que el backend de verdad serializa `activeMonths` como el entero crudo (lo que llevó a la corrección de tipos de arriba). Con esos datos reales, `npx tsx` (no la bandera `--experimental-strip-types` de Node, que no resuelve imports sin extensión entre varios ficheros `.ts`) ejecutó las funciones reales de `cycle.ts`/`cardBackground.ts`/`upcomingEvents.ts` — no una reimplementación — y confirmó las cuatro etiquetas de ciclo ("mensual", "anual", "cada 2 meses", "sep–jun"), el `≈` en el gasto aproximado, y el formato correcto del reverso para cada caso. Los 4 gastos de prueba se borraron después. Sin verificación visual en un navegador real — sigue sin haber esa herramienta en este entorno; esta mini-fase es, con diferencia, la que más se apoya en esa limitación (el giro 3D, la inclinación por ratón y el "asomo" de la cartera son los tres efectos más difíciles de confiar sin verlos).

---

## Mini-fase C — Pantalla Detalle

Apartado 12.1.5. Sin diseño propio en `Dashboard.es.md` (esa guía es solo de la pantalla Resumen) — el layout de esta página sigue la lista de la especificación directamente, reutilizando el lenguaje visual ya establecido en B (tarjeta, tokens, paneles con borde `--color-line`).

### Dos escollos reales, encontrados al verificar

Antes de entrar en el código: dos fallos reales de esta mini-fase, los dos descubiertos contra el backend de verdad, no al escribir el código.

1. **`PUT /api/expenses/{id}` exige el cuerpo completo**, a diferencia de `POST /api/expenses` (que rellena lo que falte con los valores por defecto del apartado 4.3 o del catálogo). Una primera prueba con `{"amount": 286}` solo devolvió `400`, con `name`/`icon`/`accentColor`/`description` como "obligatorios" — `RecurringExpenseUpdateRequest` no tiene el relleno de valores por defecto que sí tiene `RecurringExpenseCreateRequest`. No es un bug del backend: es una asimetría real entre los dos endpoints que esta mini-fase documenta aquí por primera vez (no estaba explícita en `Api.es.md`) para que la mini-fase D (el formulario de edición) no tropiece con lo mismo — el formulario deberá mandar el gasto entero al guardar una edición, no solo el campo que cambió.
2. **`StartDate` es `DateOnly?` (anulable) en el dominio** (`Domain/Entities/RecurringExpense.cs`), y nunca se rellena solo porque se omita al crear un gasto (`POST /api/expenses` sin `startDate` deja la columna en `null` para siempre, no "hoy"). `types.ts` lo tenía como `startDate: string` desde la mini-fase A — un campo que ningún ejemplo de `Api.es.md` mostraba vacío, así que el error pasó inadvertido hasta que un gasto de prueba real, creado sin `startDate`, lo dejó en `null` de verdad. Corregido a `string | null`; `DetailFields.tsx` (debajo) ya nace con el guardado correspondiente.

### `routes/Detail.tsx`

Reutiliza `SubscriptionCard` de B3 tal cual, sin ningún cambio en ese componente más allá del enlace "Ver detalle" (ver abajo) — la tarjeta ya sabía mostrar sus dos caras y aceptar un `flipped`/`onToggleFlip` externos, así que Detalle solo necesita su propio `useState<boolean>` local para el giro (sin la regla del periodo: esta pantalla no tiene interruptor Al mes/Al año, así que `staggerDelay` siempre es `0`).

```tsx
const [loadedId, setLoadedId] = useState(expenseId);
if (expenseId !== loadedId) {
  setLoadedId(expenseId);
  setExpense(null);
}

useEffect(() => {
  let cancelled = false;
  getExpense(expenseId).then((data) => { if (!cancelled) setExpense(data); });
  return () => { cancelled = true; };
}, [expenseId]);
```
Mismo patrón que el reinicio de `Wallet.tsx` en B3 (ajustar estado durante el *render* en vez de en un efecto aparte): sin esto, `oxlint` vuelve a marcar `react(set-state-in-effect)` — poner `setExpense(null)` al principio del efecto antes de la petición async es el mismo antipatrón de "resetear estado cuando cambia una prop" que ya apareció en B3, esta vez al navegar de un gasto a otro sin desmontar la pantalla (la ruta es la misma, solo cambia `:id`).

```tsx
async function handleStatusToggle() {
  if (!expense) return;
  await setExpenseStatus(expense.id, expense.status === "Active" ? "Cancelled" : "Active");
  const refreshed = await getExpense(expenseId);
  setExpense(refreshed);
}
```
El apartado 12.1.5 da exactamente dos botones: "Editar" (un `<Link>` a `/expenses/{id}/edit`) y "Marcar como dado de baja" **o** "Reactivar" según `status` — nunca "Pausar": la especificación no lo pide en esta pantalla, así que no se inventa un tercer botón. Tras cambiar el estado, se vuelve a pedir el detalle entero en vez de fusionar la respuesta parcial de `POST /api/expenses/{id}/status` (que no trae `charges`/`priceHistory`/`priceHistorySeries`) — más simple y sin riesgo de dejar esos tres campos desactualizados.

### `routes/detail/DetailFields.tsx`

```tsx
if (expense.startDate) {
  fields.push({ label: "Fecha de inicio", value: formatShortDate(expense.startDate) });
}
// ... trialEndDate, promoEndDate, commitmentEndDate, cada uno solo si no es null ...
if (fields.length === 0) return null;
```
"Datos del gasto" (apartado 12.1.5) no tiene una lista cerrada en la especificación — se interpreta aquí como los campos estructurados que el apartado 4.3 define como opcionales (prueba, promoción, permanencia, con sus importes asociados) y que la tarjeta no muestra ya. Cada fila es condicional por separado; la rejilla entera se oculta si el gasto no tiene ninguno de estos campos (el caso más común: un gasto sencillo sin promoción ni prueba ni permanencia).

### `routes/detail/DeadlinePanel.tsx`

Solo se pinta si `expense.cancellationDeadline` no es `null` (apartado 5.4: necesita preaviso, activo y completo). El texto "Preaviso de X {unidad}" reutiliza `noticeUnitLabel` de `lib/upcomingEvents.ts` (ahora exportada, B1) contra `expense.noticeAmount`/`noticeUnit` directamente — **no** busca el evento `CancellationDeadline` dentro de `expense.upcomingEvents`, porque esa lista está recortada a 90 días (apartado 5.5) y la fecha límite puede estar más lejos (un seguro anual con preaviso de 1 mes, por ejemplo, tiene su fecha límite real a 11 meses de la renovación). El botón "Añadir el límite a mi calendario" es un `<a href={getExpenseCalendarUrl(id)}>` normal, sin `fetch` de por medio — el navegador se encarga de la descarga del `.ics` él solo, tal cual pensaba `api/client.ts` desde la mini-fase A (`api.url`, nunca usado hasta ahora).

### `routes/detail/PriceHistoryPanel.tsx` y `PriceHistoryChart.tsx`

Solo se pinta si hay `charges` o `priceHistory` (apartado 12.1.5). El "+X %" usa `formatSignedPercent` (nuevo en `lib/format.ts`): el mismo `formatPercent` de B2 con un `+` delante cuando la subida es positiva — el ejemplo exacto del apartado 5.6 (262,40 € → 286,00 €, `percent = 8,99`) se verificó letra por letra: sale "+9,0 %", igual que dice la especificación.

```tsx
useEffect(() => {
  const line = lineRef.current;
  if (!line || points.length < 2) return;
  const length = line.getTotalLength();
  gsap.set(line, { strokeDasharray: length, strokeDashoffset: length });
  gsap.to(line, { strokeDashoffset: 0, duration: 1, ease: "power2.out" });
}, [points]);
```
`priceHistorySeries` (apartado 5.6: "la lista de cobros para el gráfico del detalle") alimenta un gráfico de línea simple — ejes por índice, no por fecha real (una simplificación: los puntos se reparten a espacios iguales en el eje horizontal en vez de proporcionalmente al tiempo transcurrido entre cobros, que habría exigido una escala de fechas aparte para un beneficio visual pequeño con pocos puntos). El trazo se dibuja al cargar con la técnica de `line.getTotalLength()` + `stroke-dasharray`/`dashoffset` — la misma que el anillo de días de B3, pero aplicada a un `path` arbitrario en vez de a un círculo, que es exactamente para lo que sirve esa técnica en SVG (funciona igual sea cual sea la forma del trazo, porque `getTotalLength()` mide el trazo real, no asume un círculo).

### El enlace "Ver detalle" en `SubscriptionCard` (B3)

```tsx
<div role="button" tabIndex={0} className={styles.outer} onClick={handleClick} onKeyDown={handleKeyDown} ...>
  ...
  {showDetailLink && (
    <Link to={`/expenses/${expense.id}`} className={styles.detailLink} onClick={(e) => e.stopPropagation()}>
      Ver detalle
    </Link>
  )}
</div>
```
Hasta esta mini-fase, `SubscriptionCard` no tenía ningún sitio al que enlazar — la pantalla Detalle no existía. El apartado 5 ya avisaba de este hueco ("la navegación al detalle debe ir por otro control... que no está en este diseño"), así que añadirlo aquí no es una desviación, es cerrar algo que la propia especificación dejaba pendiente a propósito. El cambio real: el elemento raíz de la tarjeta pasa de `<button>` a `<div role="button" tabIndex={0}>` con su propio `onKeyDown` (Enter/Espacio siguen girando la tarjeta, apartado 5 de accesibilidad) — un `<a>`/`<Link>` es "contenido interactivo", y el HTML prohíbe anidar contenido interactivo dentro de un `<button>` de verdad; con un `<div role="button">` en su lugar, anidar el enlace es válido. `onClick={(e) => e.stopPropagation()}` en el enlace evita que pulsarlo también dispare el giro de la tarjeta (los dos controles comparten el mismo elemento contenedor). `showDetailLink` es una prop opcional (por defecto `false`): la cartera de B3 la activa; `Detail.tsx` no, porque enlazar "Ver detalle" a la página en la que ya se está no tendría sentido.

### Verificación de C

Además de `npm run build`/`lint` limpios: se creó un gasto de prueba con preaviso (`noticeAmount`/`noticeUnit`) contra el backend en marcha, se le aplicó una subida de precio real vía `PUT` (con el cuerpo completo, tras el escollo 1 de arriba) y se le añadió un cobro manual — exactamente la combinación que ejercita los dos paneles opcionales a la vez. `GET /api/expenses/{id}` confirmó la forma real de `priceChange`/`cancellationDeadline`/`priceHistorySeries`, y `npx tsx` ejecutó `formatSignedPercent`/`noticeUnitLabel`/`formatCurrency` reales contra esos datos, confirmando "+9,0 %" exacto y el resto de cifras. El gasto de prueba se borró después. Sin verificación visual en un navegador real.

---

## Mini-fase D — Nuevo gasto / Editar

Apartado 12.1.7. Dividida en 2 sub-pasos: D1 (cimientos — el camino de creación, esta sección), D2 (sección Contrato, avisos, y el modo Editar).

### D1 — Cimientos del formulario

### `expenseForm/CatalogSearch.tsx`

El cuadro de búsqueda **es** el campo de nombre — no hay dos campos separados ("nombre" y "buscar en el catálogo"). Escribir busca en `GET /api/catalog?q=` con un *debounce* de 250 ms; si el usuario elige un resultado, `onSelect` rellena el resto del formulario (ver `ExpenseForm.tsx` debajo); si no elige ninguno y sigue escribiendo o se va, el texto tal cual se usa como nombre propio — cubre tanto los servicios conocidos como los que no están en el catálogo con un único control, en vez de dos.

```tsx
useEffect(() => {
  if (value.trim().length === 0) return;
  let cancelled = false;
  const timeout = setTimeout(() => { searchCatalog(value).then(...); }, 250);
  return () => { cancelled = true; clearTimeout(timeout); };
}, [value]);
```
Un primer intento ponía `setResults([])` al principio del efecto cuando `value` está vacío, antes del `return` — `oxlint` lo marcó (`react(set-state-in-effect)`), con razón: no hace falta ningún estado para "no hay nada que buscar todavía", basta con no mostrar la lista cuando `value` está vacío (`{open && value.trim().length > 0 && results.length > 0 && ...}` en el render). El efecto, así, solo hace una cosa: sincronizar con el catálogo cuando de verdad hay algo que buscar.

```tsx
<button type="button" onMouseDown={() => { onSelect(item); setOpen(false); }}>
```
`onMouseDown`, no `onClick`, en cada resultado — el `onBlur` del campo de texto (que cierra la lista) se dispara **antes** que el `onClick` de un hijo, así que un `onClick` normal nunca llegaría a ejecutarse; `onMouseDown` ocurre antes que `onBlur` en la secuencia de eventos del navegador. Es el patrón estándar de cualquier *combobox* con sugerencias.

### `expenseForm/KindChips.tsx`, `AmountModeFields.tsx`, `FrequencyFields.tsx` + `ActiveMonthsGrid.tsx`

`KindChips` son los 7 valores de `ExpenseKind` (`lib/kind.ts` gana `ALL_EXPENSE_KINDS`, el orden del apartado 4.2) como un grupo de radio-botones con pinta de *chip*.

`AmountModeFields` cambia qué campos pide según el modo (apartado 4.3): `Fixed`/`Variable` piden un único `Amount` (la etiqueta cambia a "Estimación inicial" en `Variable`, con una nota de que se recalculará con la media de cobros reales); `Approximate` pide `AmountMin`/`AmountMax` y **nunca** `Amount` — la especificación es explícita en que ese modo no lo usa.

`FrequencyFields` + `ActiveMonthsGrid`: "Cada N + unidad" (un número y un `<select>`), la fecha del próximo cobro, y la casilla "Solo en algunos meses" — desactivada cuando la unidad es `Year`, tal cual exige el apartado 4.3 ("Solo con unidad Day, Week o Month"). `ActiveMonthsGrid` codifica directamente el bitmask de 12 bits (bit 0 = enero) con un simple XOR por casilla (`value ^ (1 << index)`) — el mismo formato que decodifica `lib/cycle.ts` desde la mini-fase C, así que un gasto creado aquí con "solo en algunos meses" sale con la etiqueta de ciclo correcta ("sep–jun"...) nada más guardarlo, sin ningún código de traducción intermedio.

### `expenseForm/ExpenseFormPreview.tsx`

```tsx
{expense ? (
  <SubscriptionCard expense={expense} flipped={flipped} staggerDelay={0} onToggleFlip={...} />
) : (
  <p>Rellena el nombre y el importe para ver la tarjeta.</p>
)}
```
La vista previa "Así se verá" (apartado 12.1.7) **reutiliza la `SubscriptionCard` de B3 sin ningún cambio** — `POST /api/expenses/preview` devuelve exactamente la misma forma calculada que `GET /api/expenses` (color/icono por defecto ya resueltos, `cycleProgress`, `monthlyEquivalent`...), así que no hace falta ninguna lógica de previsualización aparte en el frontend: la tarjeta real es la vista previa real.

### `routes/ExpenseForm.tsx`

```tsx
useEffect(() => {
  let cancelled = false;
  const timeout = setTimeout(() => {
    previewExpense(buildInput(state))
      .then((result) => { if (!cancelled) setPreview(result); })
      .catch(() => { /* estado a medias mientras se escribe: se mantiene la última vista previa válida */ });
  }, 350);
  return () => { cancelled = true; clearTimeout(timeout); };
}, [state]);
```
Un único `useState<FormState>` con todos los campos como `string` (incluso los numéricos — `intervalCount`, `amount`...) para que los `<input>` sean siempre controlados sin pelear con valores intermedios inválidos (p. ej. escribir "1.5" dígito a dígito); `buildInput` convierte a los tipos reales (`parseNumber`, que trata `""` y `NaN` como `undefined`) justo antes de llamar a la API, tanto para la vista previa como para guardar — una sola función, nunca dos implementaciones del mismo mapeo. Cada cambio de cualquier campo dispara el mismo efecto con su propio *debounce* de 350 ms; un error de validación (por ejemplo, mientras el nombre está vacío y no hay `catalogId`) se traga en el `catch` sin más — la vista previa simplemente no se actualiza hasta que el formulario vuelve a ser válido, en vez de parpadear a un estado vacío en cada tecla.

```tsx
if (id) {
  return (/* placeholder: "La edición de gastos llega en la mini-fase D2." */);
}
```
La ruta `/expenses/:id/edit` ya apuntaba a este mismo componente desde la mini-fase A — aquí se detecta con `useParams` y, a falta de D2, se muestra un aviso en vez de un formulario de creación a medio rellenar con los datos de otro gasto (que sería un paso atrás real, no un simple hueco).

### Verificación de D1

Además de `npm run build`/`lint` limpios (el aviso de `set-state-in-effect` de `CatalogSearch` de arriba, corregido antes de darlo por bueno): cuatro llamadas a `POST /api/expenses/preview` contra el backend en marcha, cada una comprobando una regla distinta del apartado 4.3/4.9/10.4 — sin catálogo (`Fee` sale con `#E65A82`/`receipt`, los valores por defecto exactos de la tabla del apartado 4.9), con `catalogId: "netflix"` (nombre/tipo/color/icono rellenos desde el catálogo), `AmountMode: "Approximate"` (`isEstimate: true`, `nextChargeAmount` igual a la media de `amountMin`/`amountMax`), y con `catalogId: "colegio"` (el `activeMonths` que calcula el backend, `3903`, es bit a bit idéntico al que ya se había verificado a mano en la mini-fase C para "sep–jun" — confirma que `ActiveMonthsGrid` y el catálogo real hablan el mismo formato). Un alta de principio a fin (`POST /api/expenses` con el cuerpo exacto que construye `buildInput` → `201 Created` → `DELETE` → `204`) cierra el ciclo completo de creación. Sin verificación visual en un navegador real.

---

### D2 — Sección Contrato, avisos y modo Editar

Con ella se cierra la mini-fase D (y la pantalla Nuevo gasto/Editar) entera.

### `api/expenses.ts` — `ExpenseUpdateInput`

```ts
export type ExpenseUpdateInput = Pick<
  RecurringExpense,
  "name" | "description" | "kind" | "intervalCount" | "intervalUnit" | "anchorDate" |
  "activeMonths" | "startDate" | "endDate" | "amount" | "commitmentEndDate" |
  "earlyCancellationFee" | "promoEndDate" | "priceAfterPromo" | "trialEndDate" |
  "noticeAmount" | "noticeUnit" | "remindBeforeCharge" | "remindBeforeDeadline" |
  "accentColor" | "icon" | "catalogId"
>;
```
`ExpenseInput` (de la mini-fase A) es un `Partial<...>` — perfecto para la vista previa y el alta, donde casi todo es opcional de verdad. Para `PUT` hace falta lo contrario: un tipo donde **todo** sea obligatorio, porque `RecurringExpenseUpdateRequest.cs` no tiene ni un solo campo opcional (y, a diferencia de la petición de alta, no tiene `AmountMode`/`AmountMin`/`AmountMax` en absoluto — el comentario del propio DTO en el backend lo dice explícitamente: "RecurringExpense has no method yet to change those"). Con `ExpenseInput` normal, el compilador habría dejado pasar un `updateExpense(id, { amount: 10 })` que compila perfecto y el backend rechaza con `400` — exactamente el escollo de la mini-fase C, pero esta vez evitado en tiempo de compilación en vez de descubierto contra el backend.

### `expenseForm/ContractFields.tsx`

Los 4 interruptores del apartado 12.1.7 ("todos apagados por defecto"), cada uno como una casilla + sus propios campos que solo aparecen al marcarla — mismo patrón que "Solo en algunos meses" de D1. No hay ningún estado "intermedio": apagar un interruptor no conserva los valores a medio escribir en el formulario (siguen ahí, simplemente ocultos), pero al construir la petición (`buildCreateInput`/`buildUpdateInput` en `ExpenseForm.tsx`) un interruptor apagado siempre manda `null`/`undefined` para sus campos, nunca lo que quedara escrito — apagar y volver a guardar borra esos datos de verdad, tal cual se espera de un interruptor.

### `expenseForm/ReminderFields.tsx`

```tsx
{remindBeforeCharge != null ? (
  <label>...casilla real...</label>
) : (
  <p>El aviso antes de cada cobro se decide solo al guardar...</p>
)}
```
El apartado 12.1.7 pide dos casillas, pero solo una existe de verdad en el formulario de **alta**: `RecurringExpenseCreateRequest.cs` no tiene ningún campo para `RemindBeforeCharge` (el apartado 4.3 ya avisaba: "se fija al crear el gasto" — se calcula solo, según `chargesPerYear ≤ 6` — "y el usuario puede cambiarlo" después, editando). Poner una casilla editable en el alta que el backend ignora silenciosamente habría sido una mentira visual; en su lugar, una nota explica que se decide solo y se puede cambiar luego. En modo Editar, `remindBeforeCharge` ya no es `null` (viene del gasto cargado) y la casilla aparece de verdad, conectada a `PUT`, que sí la acepta.

### `routes/ExpenseForm.tsx` — modo Editar

```tsx
const [loadedId, setLoadedId] = useState(id);
if (id !== loadedId) {
  setLoadedId(id);
  setState(INITIAL_STATE);
  setOriginal(null);
  setRemindBeforeCharge(null);
}
```
El mismo patrón de reinicio durante el *render* que `Detail.tsx` (mini-fase C) y `Wallet.tsx` (B3) — aquí hace falta por una razón distinta a esas dos: pasar de editar el gasto 5 a editar el gasto 8 sin salir de `/expenses/:id/edit` mantiene este componente montado (react-router no lo desmonta: es la misma ruta, solo cambia el parámetro), así que sin este reinicio el formulario mostraría los datos del gasto 5 mientras pide los del 8.

```tsx
function buildUpdateInput(state, original, remindBeforeCharge) {
  return {
    ...
    startDate: original.startDate,
    endDate: original.endDate,
    accentColor: original.accentColor,
    icon: original.icon,
    ...
  };
}
```
Cuatro campos que este formulario no edita (`startDate`/`endDate`, sin casillas propias en ninguna pantalla todavía; `accentColor`/`icon`, sin selector — la especificación no pide ninguno) viajan sin tocar desde `original`, el gasto tal cual lo devolvió `GET /api/expenses/{id}` al cargar la pantalla. Sin esto, guardar cualquier edición los borraría o los dejaría en su valor por defecto — el `PUT` exige el campo igualmente (apartado "dos escollos reales" de la mini-fase C), así que la única forma de no perderlos es mandar los que ya tenía.

```tsx
<AmountModeFields ... editable={!id || state.amountMode !== "Approximate"} ... />
```
En modo Editar, si el gasto es `Approximate`, el selector de modo y los campos de importe pasan a solo lectura (una frase con el rango actual, no un `<input>`) — `RecurringExpenseUpdateRequest.cs` no tiene `AmountMin`/`AmountMax`, así que no hay ningún `PUT` que pudiera guardar un cambio ahí. Para `Fixed`/`Variable` en edición, el campo de importe sigue editable con normalidad (ese sí viaja en `Amount`, el único importe que `PUT` sabe cambiar).

### Verificación de D2

Además de `npm run build`/`lint` limpios: un alta real contra el backend en marcha con los 4 campos de contrato a la vez (permanencia, promoción, prueba, preaviso) — `GET /api/expenses/{id}` devolvió sus tres eventos próximos calculados (`TrialEnd`, `CancellationDeadline`, `PromoEnd`), confirmando que los cuatro interruptores llegan de verdad al motor de cálculo de la Fase 2. Una edición posterior con el cuerpo exacto que construiría `buildUpdateInput` (prueba apagada, penalización de permanencia subida de 50 a 60, `remindBeforeCharge` encendido a mano) confirmó que el `PUT` deja cada campo exactamente como se esperaba, incluido que `remindBeforeCharge` — que `POST` no puede tocar — sí se puede cambiar por aquí. El gasto de prueba se borró después. Sin verificación visual en un navegador real — con esta mini-fase se completa la tercera de las 7 pantallas del prototipo (Resumen, Detalle y, ahora, Nuevo gasto/Editar), quedan Previsión, Importar, Tu foto y Bienvenida.

---

## Mini-fase E — Pantalla Previsión

Apartado 12.1.6. Sin diseño propio en `Dashboard.es.md` (igual que Detalle y Nuevo gasto/Editar) — el layout sigue los apartados 5.8/5.9 y la lista de 12.1 directamente.

### `routes/forecast/ForecastTimeline.tsx`

```tsx
const windowStart = months[0].from;
const windowEnd = months[months.length - 1].to;
const totalDays = daysBetween(windowStart, windowEnd) + 1;

function leftPercent(date: string) {
  return (daysBetween(windowStart, date) / totalDays) * 100;
}
```
"Línea de 90 días con meses y nóminas" (apartado 12.1.6) — una barra horizontal donde el ancho de cada mes es su parte **real** de la ventana, no un reparto a partes iguales entre los 3-4 meses que toquen. Esto importa porque el primer y el último bloque casi siempre son parciales (`isPartial`, apartado 5.8: "recortados a la ventana") — un mes que solo aporta 5 días a la ventana de 90 debe verse visiblemente más estrecho que uno completo, y con un reparto a partes iguales eso se perdería. Las nóminas se superponen como marcadores en su posición real (`leftPercent(payday.date)`), no agrupadas aparte.

### `routes/forecast/HuchaPanel.tsx`

```tsx
const totalShouldHaveSaved = hucha.items.reduce((sum, item) => sum + item.shouldHaveSaved, 0);
```
La cifra de cabecera del apartado 12.1.6 ("Hucha con 'deberías llevar apartados'") no es un campo que la API devuelva directamente — `GET /api/forecast` da `shouldHaveSaved` **por elemento** de la hucha (apartado 5.9), nunca una suma total. Esta es la única cuenta nueva de esta mini-fase; el resto son solo campos que ya trae la API, mostrados tal cual.

### `routes/forecast/PaydayPanels.tsx` y `PaydaySetup.tsx`

```tsx
{forecast.paydays === null ? (
  <PaydaySetup settings={settings} onSaved={handlePaydaySaved} />
) : (
  <PaydayPanels beforeNextPayday={forecast.beforeNextPayday!} betweenPaydays={forecast.betweenPaydays!} />
)}
```
Apartado 5.8: `paydays`/`beforeNextPayday`/`betweenPaydays` son `null` **los tres juntos** cuando no hay nómina configurada — nunca hay que comprobar los tres por separado, con mirar `paydays` basta. Cuando son `null`, en su lugar se pinta el aviso del apartado 12.2 ("¿Qué día cobras la nómina?") — ese aviso es, en rigor, parte de "lo mínimo sin diseño propio" de la mini-fase I, pero se construye aquí porque sin él la pantalla Previsión no sirve de nada para cualquiera que no tenga ya la nómina configurada: no es adelantar trabajo de otra mini-fase por adelantarlo, es la contraparte obligada del propio estado vacío de esta pantalla.

```ts
const JUNE_DECEMBER_MASK = (1 << 5) | (1 << 11);
```
Al elegir "14 pagas" en este formulario rápido, las dos pagas extra se fijan a junio+diciembre (el valor por defecto exacto del apartado 4.7 — `2080` en el `GET /api/settings` real, verificado más abajo) sin ofrecer elegir otros dos meses: el apartado 12.2 solo pide "el día y 12 o 14 pagas" para este aviso concreto, nada de un selector de meses — eso queda para el menú de ajustes real (mini-fase I), si en algún momento hiciera falta cambiarlo.

`PaydaySetup` necesita los ajustes actuales enteros (no solo si hay nómina) porque `PUT /api/settings` exige el cuerpo completo — la misma asimetría de `POST`/`PUT` que ya aparecía en `RecurringExpense` (mini-fase C) — así que `Forecast.tsx` pide `GET /api/settings` aparte de `GET /api/forecast`, para tener con qué rellenar `reminderDaysBefore`/`reminderHour` sin tocarlos.

### Verificación de E

Además de `npm run build`/`lint` limpios: la geometría de la línea de 90 días se verificó con `npx tsx` contra los 4 bloques de mes reales que devuelve `GET /api/forecast` ahora mismo (ventana del 27 de diciembre al 27 de marzo, con hoy = 2026-12-27) — las anchuras de los 4 meses suman exactamente 100 % y son contiguas (el final de cada segmento coincide con el principio del siguiente, sin huecos ni solapes). Por separado, un `PUT /api/settings` real activando la nómina (día 25, 14 pagas) y leyendo `GET /api/forecast` después confirmó que `paydays` (3 fechas, ninguna marcada `isExtraPay` dentro de esta ventana de 90 días — las pagas extra de junio/diciembre caen fuera de ella desde finales de diciembre), `beforeNextPayday` y `betweenPaydays` llegan con la forma exacta que esperan `PaydayPanels`/`ForecastTimeline`. Los ajustes se devolvieron a su estado original (`paydayDay: null`, `paymentsPerYear: 12`) después, para no dejar la base de datos de desarrollo alterada. Sin verificación visual en un navegador real — con esta mini-fase se completa la cuarta de las 7 pantallas del prototipo (Resumen, Detalle, Nuevo gasto/Editar y, ahora, Previsión), quedan Importar, Tu foto y Bienvenida.

---

## Mini-fase F — Pantalla Importar

Apartado 12.1.2. Dividida en 2 sub-pasos: F1 (Fichero + Revisar mapeo — esta sección), F2 (lista de cobros detectados, anuales sugeridos, y el paso "Listo").

### Un bug real corregido antes de escribir nada de F1

`MappingConfidence` en `types.ts` tenía tres valores (`"High" | "Medium" | "Low"`) desde la mini-fase A — copiado de memoria, sin mirar el enum real. `Import/ColumnMapping.cs` solo tiene dos: `High`/`Low` (`Low` implica siempre `needsConfirmation: true`). No es el mismo enum que `DetectionConfidence` (`High`/`Medium`/`NotLikelyFixed`, apartado 9.6) — los dos se llaman "confianza" en español pero miden cosas distintas (la asignación de columnas, frente a si un grupo de cargos es un gasto fijo de verdad), y es fácil mezclarlos de memoria. Corregido contra el código fuente del backend, antes de que ningún componente llegara a usarlo mal.

### `routes/import/ColumnMappingTable.tsx`

El paso del apartado 12.1.2 que el propio prototipo no dibuja ("hazlo sencillo, con una tabla de 5 filas y un desplegable por dato"). La lectura literal — un desplegable por cada **columna cruda** del fichero — no encaja con lo que la API expone: `columns` son las cabeceras reales, y `mapping` son solo los índices de cuál-es-cuál. La lectura que sí encaja, y la que implementa este componente: un desplegable por cada **dato que hace falta** (fecha, concepto, e importe — o cargo/abono en su lugar), cada uno relleno con `columns` como opciones. Debajo, la tabla de 5 filas usa `sampleRows` tal cual la devuelve el backend, ya reinterpretada con el mapeo vigente — `Import/FileAnalysis.cs` las limita a exactamente 5 (`SampleRowCount`), así que no hace falta recortar nada aquí.

```tsx
const mode: "amount" | "debitCredit" = file.mapping.debitColumn != null || file.mapping.creditColumn != null ? "debitCredit" : "amount";
```
`ColumnMapping.cs`: o `AmountColumn`, o `DebitColumn`+`CreditColumn` — nunca los dos a la vez. El modo no es un estado de React aparte: se **deriva** del `mapping` que ya trae el fichero, así que no puede desincronizarse de lo que de verdad hay guardado. Cambiar de modo (`setMode`) construye el `ColumnMapping` completo con los campos del modo contrario a `null` explícitamente — mandar solo el campo que cambia dejaría colgando los de la forma anterior.

```tsx
async function applyMapping(mapping: ColumnMapping) {
  const updated = await updateImportMapping(importId, file.fileId, { mapping });
  onFileUpdated(updated);
}
```
Cada desplegable llama a esto directamente al cambiar — sin *debounce*, a diferencia de los campos de texto de otras pantallas: un `<select>` no dispara eventos a cada tecla, cada cambio ya es una decisión completa del usuario. La respuesta real de `PUT .../mapping` (confianza, `needsConfirmation`, `sampleRows` recalculadas) sustituye el fichero entero en el estado del padre — nunca se construye una versión optimista a mano, siempre se espera la respuesta real del backend antes de repintar.

### `routes/import/ReviewStep.tsx` y `FileStep.tsx`

Una sesión de importación puede tener más de un fichero (apartado 9.9: "otro banco u otro periodo") — `ReviewStep` monta una `ColumnMappingTable` por cada uno en `session.files`, y un `+ Añadir otro fichero` que llama a `POST /api/imports/{id}/files` y sustituye la sesión entera con la respuesta (que ya trae el fichero nuevo añadido a la lista). `FileStep` es deliberadamente mínimo — un solo `<input type="file">`, sin arrastrar-y-soltar — subir el primer fichero crea la sesión (`POST /api/imports`) y pasa directo al paso "Revisar"; no hay manera de volver atrás a "Fichero" todavía (el `ImportStepper` es solo indicador, apartado 12.1.2 no pide poder retroceder).

### Verificación de F1

Además de `npm run build`/`lint` limpios: se subió por `curl` el mismo extracto de Netflix que usan los tests de aceptación del backend (`ImportsCommitEndpointTests.cs` — `Fecha;Concepto;Importe` separado por `;`, fechas `dd/mm/aaaa`, coma decimal, 4 cargos de -12,99 €) — la detección automática de columnas salió con `mappingConfidence: "High"` y las 4 filas de muestra bien interpretadas (fecha/concepto/importe correctos cada una). Una corrección manual del mapeo (mandando el mismo mapeo explícitamente, simulando lo que haría el usuario al tocar un desplegable) confirmó que una asignación corregida a mano siempre vuelve con `"High"`/`needsConfirmation: false`, tal cual documenta `Api.es.md`. Por último, `GET .../detections` sobre esa misma sesión encontró la suscripción de Netflix real (1 detección, 0 descartados) antes de cancelarla (`DELETE`, `204`) — las sesiones de importación viven solo en memoria, así que no hay nada que limpiar en la base de datos aparte de esto. Sin verificación visual en un navegador real.

---

## F2 — Lista de cobros detectados, anuales sugeridos, y "Listo"

Con ella se cierra la mini-fase F (y la pantalla Importar) entera.

### `lib/chargesPerYear.ts`

```ts
export function estimateChargesPerYear(intervalCount: number, intervalUnit: IntervalUnit, activeMonths: number | null): number {
  let chargesPerYear: number;
  switch (intervalUnit) {
    case "Day": chargesPerYear = 365 / intervalCount; break;
    case "Week": chargesPerYear = 52 / intervalCount; break;
    case "Month": chargesPerYear = 12 / intervalCount; break;
    case "Year": chargesPerYear = 1 / intervalCount; break;
  }
  if (activeMonths != null && intervalUnit !== "Year") {
    chargesPerYear *= popCount(activeMonths) / 12;
  }
  return chargesPerYear;
}
```
Calcado línea a línea de `RecurringExpense.ChargesPerYear` (el método `internal` real del backend, `Domain/Entities/RecurringExpense.cs`), incluido el ajuste por `activeMonths` (recuento de bits entre 12). Hace falta una copia porque una detección (`Detection`, lo que devuelve `GET .../detections`) **no es un gasto todavía** — no tiene `monthlyEquivalent` propio, ese campo solo existe en la respuesta de un gasto real — pero el apartado 12.1.2 pide un "total mensual de lo marcado" mientras el usuario todavía está decidiendo qué aceptar, antes de guardar nada. Verificado con `npx tsx` contra cuatro casos reales (mensual, anual, bimestral, y uno con `activeMonths` de septiembre a junio) — los cuatro dieron el resultado exacto esperado.

### `routes/import/DetectionsSection.tsx`

```tsx
const [reloadToken, setReloadToken] = useState(0);

useEffect(() => {
  let cancelled = false;
  getImportDetections(importId)
    .then((result) => { if (!cancelled) { /* ...setDetections, setSelectedIds, setEdits, setError(null)... */ } })
    .catch((loadError) => { if (!cancelled) setError(...); })
    .finally(() => { if (!cancelled) setLoading(false); });
  return () => { cancelled = true; };
}, [importId, reloadToken]);

function handleRetry() {
  setLoading(true);
  setReloadToken((token) => token + 1);
}
```
Las detecciones no se guardan entre peticiones (apartado 9.6: `GET .../detections` las recalcula fresca cada vez), así que el botón "Volver a analizar" (para después de corregir un mapeo en la tabla de F1) tiene que volver a pedirlas. El primer intento llamaba a la función de carga directamente desde el `onClick` del botón **y** desde el efecto de montaje — `oxlint` marcó el efecto con el mismo aviso de B3/C (`react(set-state-in-effect)`), esta vez por una razón más simple que las anteriores: la función de carga ponía `setLoading(true)`/`setError(null)` como primeras líneas, **síncronas**, antes de cualquier `await` — exactamente lo que ese aviso vigila, sin importar si la llamada llega directa o a través de una función con nombre. La solución real no fue envolver nada en una función con nombre distinta (eso no cambia nada para el analizador): fue sacar **todas** las llamadas a `setState` del cuerpo síncrono del efecto, dejando solo las que ya iban dentro de `.then()`/`.catch()`/`.finally()` (que no cuentan, porque no se ejecutan en el mismo turno síncrono que el cuerpo del efecto) y moviendo la señal de "empieza a cargar" al propio manejador del botón (`handleRetry`), que sí es un sitio legítimo para una llamada síncrona a `setState` — no es un efecto. El efecto vuelve a ejecutarse porque `reloadToken` cambia, no porque nadie lo invoque directamente.

### `routes/import/DetectionRow.tsx` y `AnnualSuggestionsList.tsx`

El apartado 9.8 permite corregir nombre, tipo, importe, intervalo y meses activos antes de aceptar una detección; esta fila cubre los tres primeros (las correcciones más probables en la práctica — nombre mal puesto, tipo equivocado, importe que no cuadra) y deja intervalo/meses activos tal cual los propuso la detección, documentado aquí como un hueco real, no un olvido silencioso. `AnnualSuggestionsList` pinta "importe pendiente" en cuanto se marca una casilla (apartado 12.1.2, literal) — aceptar uno crea un gasto incompleto sin `Amount` ni `AnchorDate` (igual que un alta manual sin esos campos), así que el texto no es un simulacro de carga, es la vista previa honesta de lo que va a pasar.

### `routes/import/DoneStep.tsx` y `api/expenses.ts` — `expenseToUpdateInput`

```ts
export function expenseToUpdateInput(expense: RecurringExpenseDetail): ExpenseUpdateInput {
  return { name: expense.name, description: expense.description, /* ...los 21 campos, cada uno sin tocar... */ };
}
```
Apartado 9.8: el `commit` solo **avisa** de un posible cambio de precio (`priceChangeCandidates`) — nunca lo aplica él mismo. "La interfaz pregunta '¿Actualizar el precio a X €?' y, si el usuario acepta, hace el PUT normal, que crea el registro en PriceHistory" — ese PUT normal es exactamente `updateExpense`, que exige el cuerpo completo (el mismo escollo de la mini-fase C). `expenseToUpdateInput` es el paso puro que arma ese cuerpo completo a partir de un gasto ya cargado, sin tocar ningún campo — así `DoneStep.tsx` solo tiene que pedir el gasto (`getExpense`), pasarlo por esta función, y sobreescribir `amount` con el nuevo precio:

```tsx
const expense = await getExpense(candidate.expenseId);
await updateExpense(candidate.expenseId, { ...expenseToUpdateInput(expense), amount: candidate.newAmount });
```
Sin esta función, cada sitio que necesite un `PUT` de "cambia solo este campo" tendría que repetir los 21 nombres de campo a mano — ya ha pasado una vez, en `ExpenseForm.tsx` (D2), y esta es la segunda. Una tercera repetición habría sido la señal real de que hacía falta extraerla antes.

### Verificación de F2

Además de `npm run build`/`lint` limpios (el aviso de `set-state-in-effect` de arriba, corregido antes de darlo por bueno): el ciclo completo contra el backend en marcha. Un extracto de Netflix real (el mismo CSV de F1) importado y confirmado hasta crear el gasto de verdad (`createdExpenseIds: [16]`). Un segundo extracto, con el mismo concepto pero el precio subido de 12,99 € a 13,99 € (dos cargos, para que la detección saliera con confianza alta en vez de necesitar coincidencia de catálogo), importado sobre la misma base — el `commit` fusionó con el gasto ya existente (`updatedExpenseIds: [16]`) y devolvió exactamente un `priceChangeCandidate`. Aceptar ese cambio con el `PUT` que construye `expenseToUpdateInput` (más el nuevo importe) confirmó `priceChange: { from: 12.99, to: 13.99, percent: 7.7 }` en la respuesta real. El gasto de prueba se borró después. Sin verificación visual en un navegador real — con esta mini-fase se completa la quinta de las 7 pantallas del prototipo (Resumen, Detalle, Nuevo gasto/Editar, Previsión e Importar), quedan Tu foto y Bienvenida.

---

## Mini-fase G — Pantalla Tu foto

Apartado 12.1.3. Sin entrada propia en la navegación (apartado 12.3: "la navegación es Resumen y Previsión") — se llega aquí al terminar de importar, siguiendo el orden real del prototipo (Importar → Tu foto → Resumen), no el orden en que se han ido construyendo las pantallas (apartado 13: Resumen, Detalle, Nuevo gasto, Previsión, Importar, Tu foto, Bienvenida).

### `routes/snapshot/TypeBar.tsx`

```tsx
const total = byKind.reduce((sum, kind) => sum + kind.annual, 0);
const palette = chartPalette(byKind.length);
```
"Barra por tipo" (apartado 12.1.3) — una única barra segmentada, no el donut de dos anillos de B2 (esta pantalla es una foto rápida, sin interacción: no hay resaltado al pasar el ratón, ni centro con detalle). Reutiliza `chartPalette`/`rgbToCss` de `lib/colors.ts` tal cual (B2) — el mismo tipo de gasto sale del mismo color aquí y en el gráfico de Resumen, sin que haga falta ningún cambio: `chartPalette` ya es puro y determinista, no sabe nada de qué pantalla lo llama.

### `routes/Snapshot.tsx`

```tsx
const nextDeadline = summary.upcomingEvents
  .filter((event) => event.type === "CancellationDeadline")
  .sort((a, b) => (a.date < b.date ? -1 : 1))[0];
```
"Próxima fecha límite de baja" (apartado 12.1.3) no es un campo propio de `GET /api/summary` — se busca dentro de `upcomingEvents` (apartado 5.5), que mezcla los cuatro tipos de evento de todos los gastos. Dos cosas a tener en cuenta, verificadas contra el backend real: la lista ya viene ordenada por fecha (`ExpensesSummaryCalculator.cs`: `OrderBy(e => e.Date).ThenBy(e => e.ExpenseName)`), así que el `.sort()` de aquí es defensivo, no estrictamente necesario — pero tampoco cuesta nada mantenerlo, por si algún día upcomingEvents se recorta o se compone de otra fuente. Y la fecha límite real de un gasto puede no aparecer aquí en absoluto si cae más allá de los 90 días del apartado 5.5 (comprobado con un seguro cuya fecha límite "natural" ya había pasado: el backend calcula entonces la del ciclo siguiente, a 13 meses vista, fuera de la ventana) — por eso la pantalla muestra un guion en vez de asumir que esta cifra siempre existe.

El total es siempre anual (`AnimatedAmount` de B1, reutilizado sin ningún cambio) — a diferencia de Resumen, esta pantalla no tiene el interruptor Al mes/Al año; el apartado 12.1.3 pide "total anual animado", sin más.

### `routes/import/DoneStep.tsx` (F2), actualizado

El enlace final pasa de "Volver al resumen" (`/`) a "Ver tu foto" (`/snapshot`) — con la pantalla Tu foto ya construida, el flujo real de después de importar coincide por fin con el orden del propio prototipo (Importar → Tu foto → Resumen) en vez de saltarse un paso que todavía no existía.

### Verificación de G

Además de `npm run build`/`lint` limpios: 4 gastos de prueba contra el backend en marcha — tres tipos distintos (Suscripción, Suministro, Seguro) para ejercitar la barra, y un cuarto seguro con preaviso y una fecha de anclaje lo bastante cercana para que su fecha límite cayera dentro de los 90 días (a diferencia del primer intento, con una fecha de anclaje que empujaba la fecha límite real fuera de la ventana — el mismo comportamiento ya visto y documentado en la mini-fase C). `GET /api/summary` confirmó `annualTotal`/`byKind` sumando exactamente igual, y `npx tsx` confirmó tanto el formato de la fecha límite ("vie 1 ene") como que los porcentajes de la barra suman 100 %. Los 4 gastos de prueba se borraron después. Sin verificación visual en un navegador real — con esta mini-fase se completa la sexta de las 7 pantallas del prototipo (Resumen, Detalle, Nuevo gasto/Editar, Previsión, Importar y, ahora, Tu foto); queda solo Bienvenida.

---

## Mini-fase H — Pantalla Bienvenida

Apartado 12.1.1, la última de las 7 pantallas del prototipo. Dividida en 2 sub-pasos: H1 (la puerta de entrada en `/` + los dos caminos principales de Bienvenida — esta sección), H2 (Wallos y restaurar copia de seguridad).

### `routes/Home.tsx`

```tsx
Promise.all([getExpenses("all"), getSettings()]).then(([expenses, settings]) => {
  setCheck(expenses.length === 0 && !settings.isDemo ? "welcome" : "summary");
});
```
El apartado 12.1.1 dice "se muestra si no hay gastos y no está la demo activa" — eso describe una **regla de la ruta `/`**, no una pantalla con URL propia. Hasta esta mini-fase, `/` montaba `Summary` directamente y existía una ruta `/welcome` suelta (de la mini-fase A, cuando Bienvenida era solo un hueco en el enrutado). Las dos cosas estaban mal pensadas para lo que pedía la especificación: `Home.tsx` es ahora la puerta de entrada real, y `/welcome` desaparece — Bienvenida ya no tiene ningún sitio al que se pueda navegar directamente, solo aparece cuando `Home` decide que toca.

`getExpenses("all")`, no el `"active"` por defecto que usa el resto de la app — un gasto pausado o dado de baja que quedara huérfano de alguna prueba anterior cuenta igual como "hay gastos" para esta regla (`status: "all"` es justo el filtro que ya existía desde la mini-fase A para este caso exacto, sin usar hasta ahora). El estado de carga (`check === "loading"`) devuelve `null` en vez de una pantalla de "Cargando…" — el fondo de página ya es el mismo tono oscuro en todas partes (`global.css`), así que no hay ningún parpadeo que evitar, y esta comprobación es rápida (dos `GET` en paralelo).

### `routes/Welcome.tsx`

El botón "Prefiero verlo primero con datos de ejemplo" llama a `POST /api/demo` (`api/demo.ts`, escrito en la mini-fase A sin que nada lo usara hasta ahora) y navega de vuelta a `/` — no a ningún sitio fijo como `/snapshot` o la propia pantalla de Resumen: `Home` se vuelve a ejecutar, ve `isDemo: true`, y decide por su cuenta que ahora toca `Summary`. La pantalla no necesita saber a dónde ir después de activar la demo; solo necesita decirle a la puerta de entrada que vuelva a mirar.

"Traer tus datos de otra herramienta" (Wallos y copia de seguridad) todavía no hace nada de verdad — al pulsarlo aparece una nota explicando que llega en H2, en vez de dejarlo como un botón muerto sin explicación o fingir una funcionalidad que no existe.

### Verificación de H1

Esta mini-fase necesitaba probar dos estados reales de la base de datos (sin ningún gasto, y con la demo activa) que no se podían crear ni deshacer con seguridad en la base de datos de desarrollo real — que además ya tenía 3 gastos de prueba desde mucho antes de esta fase, así que nunca iba a estar realmente "vacía" para probar el camino de Bienvenida. En vez de tocarla, se arrancó una **segunda instancia del backend aparte**, contra un fichero `.db` temporal y vacío en `/tmp`, con dos variables de entorno: `ConnectionStrings__DefaultConnection` (para apuntar a ese fichero en vez de al de verdad) y `--no-launch-profile` (para no heredar el puerto fijo de `launchSettings.json`, que ya usa la instancia de desarrollo real). Contra esa instancia aislada: `GET /api/expenses?status=all` dio `[]` y `GET /api/settings` dio `isDemo: false` — exactamente las condiciones que hacen que `Home` muestre Bienvenida; `POST /api/demo` devolvió `204`, y después `GET /api/expenses?status=all` dio 14 gastos con `isDemo: true` — exactamente las condiciones que hacen que `Home` muestre Resumen. La instancia temporal se cerró y su fichero `.db` se borró; una comprobación final contra el backend real (puerto normal) confirmó que sus 3 gastos de prueba seguían ahí, sin tocar. Sin verificación visual en un navegador real — con esta mini-fase arranca la última de las 7 pantallas del prototipo.

---

## H2 — "Traer tus datos de otra herramienta"

Con ella se cierra la mini-fase H entera — y, con ella, las 7 pantallas del prototipo.

> Los dos componentes de esta sección nacieron en `routes/welcome/` (solo los usaba Bienvenida) y se movieron a `components/` en la mini-fase I, cuando el menú de ajustes los necesitó también — ver "I1 — Menú de ajustes y banda de demo" más abajo. Las rutas de aquí ya reflejan el sitio donde viven ahora, no donde nacieron.

### `components/WallosImportPanel.tsx`

```tsx
const chosen = candidates.filter((_, index) => selected.has(index)).map(({ warnings: _warnings, ...rest }) => rest);
await commitWallos({ candidates: chosen });
```
Apartado 11.2: "sin ninguna sesión — commit recibe la lista completa de candidatos elegidos, ya editados si hace falta, no un identificador de algo guardado en el paso anterior". Eso simplifica este panel frente al importador bancario de la mini-fase F: no hace falta ningún `importId` ni `GET` aparte para "volver a pedir" nada — `POST /api/import/wallos/preview` ya devuelve la lista entera de golpe, con sus avisos por candidato, y lo único que hace falta antes de mandarla de vuelta es quitar `warnings` (el único campo que `WallosCommitCandidateRequest` no acepta, confirmado contra el DTO real del backend). El `_warnings` del destructuring lleva el guion bajo porque es value intencionadamente descartado, no un olvido — `oxlint` no lo marca como variable sin usar gracias a esa convención.

### `components/BackupRestorePanel.tsx`

El texto de confirmación ("Se sustituirán todos tus datos actuales") es literal del apartado 11.1 — no una paráfrasis. `restoreBackup` no devuelve nada que mostrar (`204 No Content`, apartado 7.4 de `Api.es.md`), así que el panel solo necesita esperar a que la promesa resuelva y avisar al padre (`onRestored`) para que navegue; no hay ningún cuerpo de respuesta que inspeccionar.

### `routes/Welcome.tsx` — el interruptor de tres estados

```tsx
type OtherTool = "closed" | "choice" | "wallos" | "backup";
```
"Traer tus datos de otra herramienta" no abre ninguna ruta nueva — vive dentro de la propia `Welcome.tsx` como un pequeño interruptor de estado: cerrado, eligiendo herramienta, o dentro de uno de los dos paneles. Mantenerlo así (en vez de, por ejemplo, `/welcome/wallos` y `/welcome/backup` como rutas aparte) refleja lo que es de verdad: un desvío dentro de la misma pantalla, no un sitio nuevo al que llegar por URL — nadie debería poder enlazar directamente a "restaurar copia" sin haber pasado antes por Bienvenida.

### Verificación de H2

Dos verificaciones con datos reales, cada una con una estrategia distinta según lo destructivo que es el camino:

**Wallos** se probó directamente contra el backend de desarrollo en marcha — crear un gasto de Wallos no destruye nada, así que no hacía falta ninguna instancia aparte. Se subió el mismo JSON de ejemplo que usan los tests de aceptación del backend (`WallosImportEndpointTests.cs`: claves legibles tipo "Payment Cycle"/"Next Payment", precio en dólares) — la vista previa devolvió a Netflix con un aviso real ("Importe en otra moneda (USD): revísalo"), confirmando que el panel sabe mostrar avisos reales, no solo la lista "feliz" sin ninguno; el `commit` con el cuerpo exacto que construye el panel (sin `warnings`) creó el gasto de verdad, comprobado contra `GET /api/expenses/{id}` y borrado después.

**Restaurar copia** sí es destructivo por diseño (sustituye *todos* los datos), así que se verificó con la misma técnica de instancia de backend aparte, contra un `.db` temporal en `/tmp`, que ya sirvió en H1 — nunca contra la base de datos de desarrollo real. Dentro de esa instancia aislada: un gasto ("Original"), una copia exportada de ese estado, un segundo gasto ("Extra") para desviar el estado actual, y al restaurar la copia guardada, `GET /api/expenses?status=all` volvió a dar solo "Original" — con un id nuevo (3, no 1), confirmando que los ids nacen de nuevo al restaurar, tal cual documenta el apartado 11.1. La instancia temporal se cerró y su fichero `.db` se borró; una comprobación final contra el backend real confirmó que sus 3 gastos de prueba de siempre seguían exactamente igual. Sin verificación visual en un navegador real — con esta mini-fase quedan completas las 7 pantallas del prototipo del apartado 12.1.

---

## Mini-fase I — Lo mínimo del apartado 12.2

Las 7 pantallas del prototipo ya están completas (mini-fase H) — esto es lo que el apartado 12.2 pide "sin diseño propio". Dividida en 2 sub-pasos: I1 (menú de ajustes + banda de demo — esta sección), I2 (en Resumen: pausados/dados de baja y gastos incompletos).

### I1 — Menú de ajustes y banda de demo

### Reubicación de `WallosImportPanel`/`BackupRestorePanel`

El apartado 12.2 pide "Restaurar copia" e "Importar desde Wallos" como dos elementos del menú de ajustes — los dos ya existían, construidos en la mini-fase H2 para la pantalla Bienvenida. En cuanto apareció un segundo sitio real que los necesitaba (no uno hipotético), se movieron de `routes/welcome/` a `components/` (junto con su hoja de estilos, renombrada de `OtherTools.module.css` a `DataToolPanels.module.css` — "otras herramientas" tenía sentido solo desde la perspectiva de Bienvenida) — ni `WallosImportPanel.tsx` ni `BackupRestorePanel.tsx` cambiaron una sola línea de su lógica, solo la carpeta donde viven y las rutas relativas de sus `import`.

### `components/Header.tsx` gana una dependencia de datos

```tsx
useEffect(() => {
  getSettings().then((data) => setSettings(data));
}, []);

return (
  <>
    {settings?.isDemo && <DemoBanner />}
    <header>...</header>
  </>
);
```
Hasta esta mini-fase, `Header` era puramente estático — ningún `fetch`, ninguna dependencia de datos. El menú de ajustes necesita saber los ajustes actuales (para la Nómina, y para "Salir de la demo" solo si `isDemo`) y la banda de demo necesita lo mismo — así que `Header` pide `GET /api/settings` por su cuenta, una vez, y lo que decida (mostrar la banda, qué llevarle al menú) sale gratis en cualquier pantalla que ya montara `Header`. La alternativa — que cada pantalla pidiera sus propios ajustes y se los pasara a `Header` por *prop* — habría significado tocar las 6 pantallas que ya usan `Header`, por algo que en realidad es una preocupación del propio `Header`, no de quien lo monta.

### `components/SettingsMenu.tsx`

Los 8 elementos del apartado 12.2, como una lista desplegable bajo un botón "Ajustes" nuevo en la cabecera — sin diseño propio, así que el estilo es el más simple posible (una tarjeta flotante con filas de texto). Cuatro de los ocho son enlaces o navegación directa sin ningún estado propio (Descargar calendario → `api.url` de `api/calendar.ts`; Exportar copia → `api.url` de `api/backup.ts`; Importar extracto → `<Link to="/import">`); los otros cuatro cambian la sección visible dentro del propio menú (Nómina, Restaurar copia, Importar desde Wallos, Acerca de), con un botón "← Atrás" para volver a la lista. "Salir de la demo" solo aparece si `settings.isDemo` — nunca un elemento deshabilitado cuando no aplica, directamente no está.

```tsx
function afterDataToolSuccess() {
  onClose();
  navigate("/");
}
```
Reutilizar `WallosImportPanel`/`BackupRestorePanel` desde aquí significa decidir a dónde ir después de un éxito — distinto de Bienvenida (donde Wallos lleva a `/snapshot`, como el resto del flujo de importación inicial). Desde el menú de ajustes, con la app ya en uso, no tiene sentido mandar a alguien a la pantalla de "primera foto" por haber añadido un par de suscripciones más — simplemente se cierra el menú y se vuelve a `/`, donde lo que sea que haya cambiado ya se refleja en Resumen.

### `components/settingsMenu/PaydayEditor.tsx`

```tsx
const [day, setDay] = useState(settings.paydayDay != null ? String(settings.paydayDay) : "");
```
A diferencia de `PaydaySetup.tsx` (Previsión, mini-fase E), pensado solo para la primera vez (siempre arranca en blanco, y solo se muestra mientras no hay nómina configurada), este editor está disponible siempre y arranca con lo que ya hubiera guardado — una nómina configurada es un ajuste normal que revisar, no un aviso de una sola vez. La regla de `extraPayMonths` se escribió para no pisar un valor ya guardado: `paymentsPerYear === 14 && settings.paymentsPerYear !== 14` — el valor por defecto de junio+diciembre (`lib/payday.ts`, extraída de `PaydaySetup.tsx` en este mismo sub-paso, ahora que tiene un segundo uso real) solo se aplica al **pasar** de 12 a 14 pagas, nunca al volver a guardar con 14 pagas ya puestas (donde `settings.extraPayMonths` podría ya tener un valor distinto, por ejemplo tras restaurar una copia con otros meses de paga extra).

### `components/settingsMenu/AboutPanel.tsx` y `lib/appInfo.ts`

```ts
export const SOURCE_CODE_URL = "https://github.com/Manueh9/SubscriptionManager";
export const LICENSE_LABEL = "AGPL-3.0-or-later";
export const APP_VERSION = "0.2.0";
```
Apartado 16.4: la URL del código fuente "va en una constante de configuración (`SourceCodeUrl`) que quien haga una versión derivada debe cambiar por la suya" — no una variable de entorno ni una opción de configuración en tiempo de ejecución, a propósito: la obligación de la AGPL es que el *código fuente* diga dónde está el código fuente, y eso tiene que seguir siendo cierto aunque alguien despliegue la app con una configuración distinta. `APP_VERSION` se queda en `"0.2.0"` a mano, el mismo valor que la etiqueta `v0.2.0` de git y la última entrada publicada de `CHANGELOG.es.md` — subió desde `"0.1.0"` en el mismo commit de release que cerró la Fase 8 y corrigió los dos bugs de la Cartera (ver "Después de la Fase 8" más abajo); no hay ningún proceso automático de versionado todavía que lo mantenga sincronizado solo.

### `components/DemoBanner.tsx`

Texto literal del apartado 12.2 ("Estás viendo datos de ejemplo · Salir de la demo"). Su propio botón "Salir de la demo" es una segunda forma de llegar a lo mismo que el menú de ajustes ya ofrece — intencionado, no una casualidad: el apartado 12.2 pide los dos sitios por separado (la banda, y el elemento del menú "solo en demo").

### Verificación de I1

Dos de los ocho elementos del menú (Nómina, Salir de la demo) tocan estado real de la aplicación; los otros seis son enlaces o navegación pura, ya verificados en mini-fases anteriores (G para el calendario, H2 para Wallos/copia de seguridad). Para los dos que sí hacía falta probar, y dado que la base de datos de desarrollo real ya tiene gastos (no puede activar la demo, que exige la lista vacía — apartado 11.4), se usó una tercera instancia de backend aparte, contra otro `.db` temporal en `/tmp` (la misma técnica de H1/H2): `POST /api/demo` → `GET /api/settings` confirmó `isDemo: true`/`paymentsPerYear: 14`; `DELETE /api/demo` → `GET /api/expenses?status=all` volvió a dar `[]` y `GET /api/settings` volvió a los valores por defecto exactos (`paydayDay: null`, `paymentsPerYear: 12`, `isDemo: false`) — el ciclo completo que disparan tanto `DemoBanner` como "Salir de la demo" del menú. Por separado, dos `PUT /api/settings` consecutivos confirmaron la regla de `PaydayEditor`: pasar de 12 a 14 pagas pone `extraPayMonths` a `2080` (junio+diciembre); volver a guardar con 14 pagas y un `extraPayMonths` distinto (`132`, un valor cualquiera para la prueba) lo deja tal cual, sin pisarlo. La instancia temporal se cerró después y la base de datos de desarrollo real, comprobada una vez más, seguía exactamente igual (los mismos 3 gastos de prueba de siempre, los mismos ajustes por defecto). Sin verificación visual en un navegador real.

### I2 — Resumen: pausados/dados de baja y gastos incompletos

Con esta cierran la mini-fase I y, con ella, toda la Fase 8: las 7 pantallas del prototipo (apartado 12.1) más "lo mínimo" sin diseño propio del apartado 12.2.

### `routes/Summary.tsx`: una sola petición, tres listas derivadas

```tsx
getExpenses("all").then((data) => {
  if (!cancelled) setExpenses(data);
});
```
Hasta I1, `Summary.tsx` pedía `getExpenses("active")` — bastaba, porque la Cartera solo quería gastos activos. La sección plegable de I2 necesita los pausados/dados de baja, que ese filtro deja fuera, así que la petición pasa a `"all"` y las tres listas que la pantalla necesita salen del mismo array, cada una con su propio filtro:
```tsx
const incompleteExpenses = expenses?.filter((expense) => expense.isIncomplete) ?? [];
const inactiveExpenses = expenses?.filter((expense) => expense.status !== "Active") ?? [];
const activeExpenses = expenses?.filter((expense) => expense.status === "Active" && !expense.isIncomplete);
```
`incompleteExpenses` no filtra por `status` a propósito — nada en la API ni en la spec dice que un gasto incompleto tenga que estar `Active`, así que uno pausado e incompleto a la vez aparecería en los dos sitios (el aviso de incompletos y la sección plegable), con un enlace distinto en cada uno (editar vs. ver detalle) — ambas cosas son ciertas sobre él, no hace falta elegir una.

### `routes/summary/IncompleteNotice.tsx`

La primera vez que `isIncomplete`/`missingFields` (presentes en la API desde la Fase 2, apartado 7) reciben algo de interfaz. Hasta ahora `Summary.tsx` solo los usaba para **excluir** esos gastos de la Cartera (el comentario que decía "tendrán su propio aviso en la mini-fase I" venía de B3) — sin ningún enlace para completarlos, un gasto incompleto (nacido de un alta manual sin `anchorDate`, o de un anual sugerido de la mini-fase H3 del importador) se quedaba sin ningún sitio visible desde donde terminarlo. El aviso, literal del apartado 12.2 ("Tienes N gastos sin completar"), lleva un enlace por nombre a `/expenses/{id}/edit` — no un enlace genérico, porque puede haber más de uno y cada cual necesita su propia pantalla de edición.

### `routes/summary/PausedAndCancelledSection.tsx`

```tsx
<details className={styles.wrapper}>
  <summary className={styles.summary}>Pausados y dados de baja ({expenses.length})</summary>
  ...
</details>
```
Un `<details>`/`<summary>` nativo del HTML, no un acordeón hecho a mano con `useState` — "sección plegable" (apartado 12.2) es justo lo que el elemento ya hace por su cuenta, plegado por defecto sin el atributo `open`, sin necesitar una sola línea de JavaScript para el propio plegado. Cada gasto enlaza a `/expenses/{id}` (su Detalle), no a su edición — a diferencia de `IncompleteNotice`, porque aquí no hay nada que completar, solo algo que consultar (por qué está pausado, cuándo se dio de baja).

### Verificación de I2

El aviso de incompletos se comprobó directamente contra la base de datos de desarrollo real: sus 3 gastos "Test" de siempre son `Active`/`isIncomplete: true`, el caso exacto que `IncompleteNotice` debía mostrar, sin tocar nada. La sección plegable necesitaba un gasto `Paused` o `Cancelled`, que la base de datos real no tiene, así que se usó una cuarta instancia de backend aparte (misma técnica que I1): un `POST /api/expenses` con `anchorDate` (completo) seguido de `POST /api/expenses/{id}/status` con `{"status":"Paused"}` confirmó que `GET /api/expenses?status=all` devuelve exactamente lo que las tres listas derivadas de `Summary.tsx` esperan — un gasto `Active`/incompleto y otro `Paused`/completo en el mismo array, con `status` como el string exacto (`"Active"`, `"Paused"`) que usan los filtros. La instancia temporal se cerró después y la base de datos de desarrollo real, comprobada de nuevo, seguía intacta (los mismos 3 "Test" de siempre). Sin verificación visual en un navegador real.

---

## Después de la Fase 8 — release `v0.2.0`

Con la Fase 8 ya cerrada (mini-fase I2), tres cambios más entraron en el mismo commit de versión (`chore: release 0.2.0`), fuera de cualquier mini-fase — el primer MVP con frontend completo encontró un hueco real en cuanto alguien pudo usarlo de verdad:

- **`routes/Welcome.tsx` gana una cuarta opción, "Empezar de cero"**: un `<Link to="/expenses/new" className={styles.tertiaryOption}>`, visible junto a "Traer tus datos de otra herramienta" (solo cuando ese panel está cerrado, para no saturar la pantalla). No estaba en el apartado 12.1.1 de la especificación — ese solo contempla "Importar el extracto" o "Traer tus datos de otra herramienta" — pero sin ella no había ninguna forma de llegar a `/expenses/new` (el alta manual) antes de tener ya al menos un gasto, porque `Home.tsx` siempre manda a Bienvenida mientras la lista esté vacía. `.tertiaryOption` (en `Welcome.module.css`) reutiliza el mismo aspecto con borde de `.secondaryOption`, pero como enlace (centrado, sin subrayado) en vez de botón.
- **`routes/summary/Wallet.tsx` — el efecto de entrada de GSAP se limpia con `.revert()`, no con `.kill()`**: en desarrollo, `React.StrictMode` invoca cada efecto dos veces al montar. La primera vez, `gsap.from(slots, { opacity: 0, ... })` fija `opacity: 0` en el estilo inline de las tarjetas; `.kill()` paraba la animación a media marcha **sin deshacer** ese estilo, así que la segunda invocación del efecto creaba otro `gsap.from(...)` que leía la "llegada" implícita del estilo inline ya puesto (`opacity: 0`) — la animación no tenía nada que animar, y las tarjetas se quedaban invisibles para siempre. `.revert()` sí deshace los estilos inline que GSAP puso, dejando el elemento limpio para la segunda invocación.
- **`routes/summary/SubscriptionCard.module.css` — `.tilt` gana `transform-style: preserve-3d`**: sin esa propiedad en el contenedor intermedio entre `.outer` (que define la `perspective`) y `.inner` (que gira en 3D con su propio `preserve-3d`), el navegador podía aplanar la escena 3D de `.inner` al componerla dentro de `.tilt`, rompiendo el cálculo de qué cara (`backface-visibility: hidden`) debía mostrarse — la tarjeta desaparecía justo al completar el giro. El arreglo completa la cadena de `preserve-3d` de extremo a extremo.

De paso, `lib/appInfo.ts` sube `APP_VERSION` a `"0.2.0"` (el mismo valor que el tag `v0.2.0` de git y la entrada más reciente de `CHANGELOG.es.md`) — ver la nota de la sección de `AboutPanel.tsx` más abajo, que queda actualizada con este mismo valor.

---

<p align="center"><sub>Última actualización: 2026-12-27 (Fase 8 completa — mini-fase I2, las 7 pantallas del prototipo más lo mínimo del apartado 12.2 — y el release <code>v0.2.0</code> justo después)</sub></p>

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

<p align="center"><sub>Última actualización: 2026-12-25 (Fase 8, mini-fase A)</sub></p>

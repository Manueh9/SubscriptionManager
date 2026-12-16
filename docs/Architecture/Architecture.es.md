# 🏛️ Arquitectura y Ciclo de Vida de una Petición

[🇬🇧 English](./Architecture.en.md) | 🇪🇸 **Español**

> Cómo arranca el backend, cómo viaja una petición de principio a fin, y de qué es responsable cada fichero. Ver la [Referencia de la API](../Api/Api.es.md) para los contratos de cada endpoint y [Base de Datos](../Database/Database.es.md) para el esquema — este doc trata sobre la fontanería que los conecta.
>
> **Aviso**: los ejemplos concretos de abajo que usan `Category`/`Subscription` o sus endpoints describen el modelo **anterior** a la Fase 1 (ya borrado) — la fontanería que describen (Kestrel, DI, el pipeline de middleware, EF Core) sigue siendo exactamente la misma, solo cambiarán los nombres. Pendiente de reescribir con un ejemplo de `RecurringExpense`/`ChargeRecord` — sus controllers ya existen (`/api/expenses`, Fase 1 completa), pero esta reescritura todavía no se ha hecho — ver el [Roadmap](../Roadmap/Roadmap.es.md).

---

## 📋 Índice

1. [Secuencia de arranque](#-secuencia-de-arranque)
2. [Ciclo de vida de una petición](#-ciclo-de-vida-de-una-petición)
3. [Referencia por fichero](#-referencia-por-fichero)

---

## ▶️ Secuencia de arranque

Todo empieza en `Program.cs`, que se ejecuta de arriba a abajo como una secuencia de instrucciones (no hay un método `Main` — es un fichero de top-level statements):

```mermaid
flowchart TD
    A["WebApplication.CreateBuilder(args)<br/>lee appsettings.json / appsettings.Development.json<br/>y launchSettings.json"] --> K["builder.WebHost.ConfigureKestrel:<br/>MaxRequestBodySize = 10 MB"]
    K --> B["Registra servicios en el contenedor de DI:<br/>AddControllers, AddOpenApi,<br/>AddExceptionHandler x2, AddProblemDetails,<br/>AddSingleton&lt;TimeProvider&gt;,<br/>AddDbContext&lt;SubscriptionManagerDbContext&gt;<br/>(ruta resuelta por DatabaseConnectionStringProvider)"]
    B --> C["builder.Build()<br/>construye la app y su contenedor de DI"]
    C --> S["StartupSecurity.EnsureLoopbackOnly(app.Urls)<br/>lanza una excepción y no arranca<br/>si alguna URL no es localhost/127.0.0.1/::1"]
    S --> D["Construye el pipeline de middleware, en orden:<br/>UseHostFiltering (AllowedHosts: localhost;127.0.0.1;[::1])<br/>UseExceptionHandler<br/>MapOpenApi (solo en Development)<br/>UseHttpsRedirection<br/>MapControllers"]
    D --> G{"¿Entorno == Testing?"}
    G -- "No (app real)" --> H["DatabaseMigrationService.ApplyPendingMigrations:<br/>si hay migración pendiente y el .db ya existe,<br/>copia a backups/ (conserva 10) y migra"]
    G -- "Sí (WebApiFactory de los tests)" --> E
    H --> E["app.Run()<br/>Kestrel empieza a escuchar en la URL configurada<br/>(p. ej. http://localhost:5166, desde launchSettings.json)"]
    E --> F(["El proceso se queda aquí,<br/>gestionando peticiones hasta que se detiene (Ctrl+C)"])
```

Un par de cosas que merece la pena resaltar:

- **El orden importa.** `UseHostFiltering()` va el primero de todos los middlewares — una petición con una cabecera `Host` no permitida se rechaza antes de que nada más la toque. `UseExceptionHandler()` va justo después, así que envuelve cada acción del controller en un try/catch a nivel de middleware — cualquier excepción sin capturar lanzada dentro de una acción se atrapa aquí antes de que, si no, tumbara la petición. Ver [Ciclo de vida de una petición](#-ciclo-de-vida-de-una-petición) más abajo.
- **`AddDbContext` en sí no toca la base de datos.** Solo registra *cómo* crear un `SubscriptionManagerDbContext` — la ruta por defecto (`%AppData%/SubscriptionManager/data.db`, o la que haya en `ConnectionStrings:DefaultConnection`) se calcula antes, en `DatabaseConnectionStringProvider`, pero la conexión en sí se abre de forma perezosa, la primera vez que algo la usa.
- **El esquema se migra solo al arrancar, salvo en los tests.** `Program.cs` llama a `DatabaseMigrationService.ApplyPendingMigrations` justo antes de `app.Run()` — si hay una migración pendiente, hace copia de seguridad del `.db` existente (si lo hay) antes de aplicarla. Esto se salta por completo cuando el entorno es `"Testing"` (lo marca `WebApiFactory`), porque ahí la base de datos en memoria se crea de otra forma, vía `EnsureCreated()` — ver [Base de Datos](../Database/Database.es.md) para el detalle de la ubicación y las copias de seguridad.
- **Esta API no tiene autenticación**, así que dos capas de defensa la protegen de ser alcanzable desde la red: `StartupSecurity.EnsureLoopbackOnly` impide arrancar si está configurada para escuchar en otra interfaz que no sea loopback, y `UseHostFiltering()` (vía la clave `AllowedHosts` de `appsettings.json`) rechaza con `400` cualquier petición cuya cabecera `Host` no sea `localhost`/`127.0.0.1`/`::1` — la defensa habitual contra ataques de *DNS rebinding* desde una pestaña del navegador.

---

## 🔁 Ciclo de vida de una petición

Una vez Kestrel está escuchando, esto es lo que le pasa a una petición HTTP, desde el cliente hasta la base de datos y vuelta:

```mermaid
sequenceDiagram
    participant Client as Cliente
    participant Kestrel
    participant ExcHandler as Middleware de<br/>manejo de excepciones
    participant Router as Routing +<br/>Model Binding
    participant Controller as Controller
    participant DbContext
    participant SQLite

    Client->>Kestrel: Petición HTTP (p. ej. POST /api/Subscriptions)
    Kestrel->>ExcHandler: reenvía la petición
    ExcHandler->>Router: try { ... }
    Router->>Router: hace match de la ruta, enlaza el body JSON a un DTO,<br/>ejecuta [EnumDataType] / otra validación de modelo

    alt la validación de modelo falla
        Router-->>Client: 400 Bad Request (ValidationProblemDetails)<br/>— la acción nunca se ejecuta
    else la validación de modelo pasa
        Router->>Controller: invoca la acción correspondiente
        Controller->>DbContext: consulta / añade / actualiza entidades
        DbContext->>SQLite: SQL (vía el proveedor de Sqlite)
        SQLite-->>DbContext: filas / filas afectadas
        DbContext-->>Controller: entidades, o una excepción lanzada

        alt la acción termina normalmente
            Controller-->>Client: 200 / 201 / 204 / 404 / 409<br/>(lo que devuelva esa acción)
        else la acción lanza (p. ej. un guard clause, o falla SaveChangesAsync)
            Controller--xExcHandler: la excepción se propaga hacia arriba
            ExcHandler->>ExcHandler: catch (Exception) —<br/>prueba cada IExceptionHandler registrado en orden
            ExcHandler-->>Client: 400 (ArgumentExceptionHandler),<br/>409 (DbUpdateExceptionHandler),<br/>o 500 (nadie lo reclamó)
        end
    end
```

Los dos `IExceptionHandler` y el helper `TrySaveChangesAsync` de los controllers son una versión más detallada de esta misma decisión — ver el diagrama de flujo en las [Notas generales](../Api/Api.es.md#notas-generales) de la Referencia de la API.

Un `GET` sigue la misma forma sin que las ramas "la acción lanza" hagan gran cosa — no hay ninguna escritura que pueda fallar, así que normalmente es solo routing → controller → `DbContext` (de solo lectura, vía `AsNoTracking()` donde no se muta nada) → SQLite → respuesta.

---

## 📂 Referencia por fichero

Un párrafo por fichero (o por grupo de ficheros muy relacionados), organizados igual que las carpetas.

### `Program.cs`

Compone la aplicación: configura el límite de subida de Kestrel, registra servicios (controllers, OpenAPI, los dos manejadores de excepciones, un `TimeProvider`, el `DbContext`), comprueba que solo va a escuchar en loopback, construye el pipeline de middleware, aplica las migraciones pendientes (salvo en el entorno `"Testing"`) y luego empieza a escuchar. Ver [Secuencia de arranque](#-secuencia-de-arranque) arriba — es el único fichero del proyecto que se ejecuta incondicionalmente al arrancar el proceso.

### `Infrastructure/StartupSecurity.cs`

Un único método, `EnsureLoopbackOnly`, llamado desde `Program.cs` justo después de `builder.Build()`. Recorre las URLs configuradas (`app.Urls`) y lanza una excepción — impidiendo que la app arranque — si alguna no es `localhost`, `127.0.0.1` o `::1`. Es la garantía en código de que esta API, que no tiene autenticación, nunca escucha accidentalmente en `0.0.0.0` ni en una IP de red real.

### `Controllers/`

Un controller por recurso, cada uno una capa fina que valida precondiciones que un atributo `[EnumDataType]` no puede expresar (¿existe el id referenciado? ¿ya está usado ese nombre?), delega la regla de negocio real a la entidad de dominio, y traduce el resultado a un código de estado HTTP. Ninguno contiene lógica de validación que pertenezca a `Domain/` — p. ej. "el precio no puede ser negativo" vive en `Subscription`, no aquí.

- **`CategoriesController`** — CRUD de `Categories`. `Create`/`Update` comprueban primero si el nombre ya existe, y luego guardan vía `TrySaveChangesAsync` como red de seguridad ante una carrera.
- **`SubscriptionsController`** — CRUD de `Subscriptions`, más tres sub-recursos en el mismo prefijo de ruta: `PUT .../price` (delega en `Subscription.ChangePrice`, y además persiste una fila de `PriceHistory`), `PUT .../status` (delega en `Subscription.ChangeStatus`), y `GET .../upcoming` (carga las suscripciones activas y luego llama a `Subscription.GetNextRenewalDate` sobre cada una en memoria — el cálculo de la fecha de renovación no es expresable como SQL que EF Core pueda traducir, así que tiene que ejecutarse una vez las filas ya están cargadas).
- **`PriceHistoriesController`** — `GET` de solo lectura (opcionalmente filtrado por `subscriptionId`) y `GET /{id}`. Sin `POST`/`PUT`/`DELETE`: los registros solo se crean como efecto secundario del endpoint de cambio de precio de `SubscriptionsController`.
- **`ExpensesController`** — un único `GET /summary` de solo lectura, que agrega el coste de cada suscripción `Active` en un total mensual/anual. No es un recurso CRUD propio — informa sobre `Subscriptions`.

### `DTO/`

`record`s simples — las formas que cruzan la frontera HTTP, mantenidas deliberadamente separadas de las entidades de dominio para que el contrato público de la API pueda evolucionar sin depender del modelo de persistencia. Nombrados `*Request` para los cuerpos de petición y `*Response` para lo que devuelve un controller; `[EnumDataType]` sobre una propiedad `BillingCycle`/`SubscriptionStatus` es el único atributo de validación en uso (ver [Notas generales](../Api/Api.es.md#notas-generales) para qué rechaza exactamente).

### `Domain/Entities/`

Las reglas de negocio viven aquí, no en los controllers — es el único sitio del código al que se le permite lanzar `ArgumentException`/`ArgumentOutOfRangeException` ante datos inválidos.

- **`Category`** — solo un nombre. `EnsureIsValid` rechaza un nombre vacío/en blanco tanto en la construcción como en `Rename`.
- **`Subscription`** — la entidad más rica. Más allá de la construcción y `UpdateDetails`, posee tres operaciones que deliberadamente *no* se exponen como simples setters de propiedad porque cada una tiene una regla asociada: `ChangePrice` (devuelve un `PriceHistory` para que quien la llame lo persista — ver abajo), `ChangeStatus` (rechaza un cambio de estado al mismo valor), y `GetNextRenewalDate` (cálculo de fechas puro, sin efectos secundarios — ver el diagrama de flujo en la [Referencia de la API](../Api/Api.es.md#-subscriptions)).
- **`PriceHistory`** — un registro inmutable de un cambio de precio. Su constructor es la única forma de crear uno (sin setters, sin `Update`), y rechaza un precio negativo o un "cambio" al mismo precio — razón por la cual `ChangePrice` en `Subscription` no puede quedarse en silencio sin hacer nada.

Las tres tienen un constructor privado sin parámetros solo para que EF Core las materialice — el código de la aplicación nunca puede construir una inválida.

### `Domain/enum/`

`BillingCycle` (`Day`/`Monthly`/`Yearly`) y `SubscriptionStatus` (`Active`/`Paused`/`Cancelled`). Se guardan como enteros simples en SQLite (ver [Base de Datos: Referencia de enums](../Database/Database.es.md#-referencia-de-enums)) y se validan en la frontera de la API vía `[EnumDataType]` sobre los DTOs de arriba — un valor no definido nunca llega a estas entidades.

### `Infrastructure/ArgumentExceptionHandler.cs` y `DbUpdateExceptionHandler.cs`

Los dos `IExceptionHandler` registrados en `Program.cs` e invocados por el middleware `UseExceptionHandler()` — ver [Ciclo de vida de una petición](#-ciclo-de-vida-de-una-petición) arriba. `ArgumentExceptionHandler` reclama cualquier cosa lanzada por los guard clauses de `Domain/Entities/` y la traduce a `400`. `DbUpdateExceptionHandler` reclama una `DbUpdateException` solo cuando es una violación de restricción genuina (vía `DbUpdateExceptionExtensions.IsConstraintViolation`, abajo) y la traduce a `409` — cualquier otra cosa (p. ej. un bloqueo transitorio de SQLite) se deja salir como `500`.

### `Infrastructure/Persistence/SubscriptionManagerDbContext.cs`

El `DbContext` de EF Core — expone los tres `DbSet` y conecta las configuraciones Fluent API de abajo vía `ApplyConfigurationsFromAssembly`. Se crea una instancia por petición (el scoping estándar de DI de ASP.NET Core) y se inyecta en el controller que la necesite.

### `Infrastructure/Persistence/DbUpdateExceptionExtensions.cs` y `SubscriptionManagerDbContextExtensions.cs`

Dos pequeños helpers de métodos de extensión compartidos entre los controllers y `DbUpdateExceptionHandler`, así que "qué cuenta como un conflicto real de base de datos" se define exactamente una vez: `IsConstraintViolation()` inspecciona la `SqliteException` interna de una `DbUpdateException` buscando el código de error `19` (`SQLITE_CONSTRAINT`); `TrySaveChangesAsync()` envuelve `SaveChangesAsync()` en un `catch` filtrado por esa misma comprobación, devolviendo `false` solo ante una violación de restricción genuina — cualquier otra cosa no se captura en absoluto, así que se propaga hasta `DbUpdateExceptionHandler`, que tampoco la reclamará, terminando en un `500` genuino.

### `Infrastructure/Persistence/DatabaseConnectionStringProvider.cs`

Calcula la cadena de conexión que usa `Program.cs` al registrar el `DbContext`: si `ConnectionStrings:DefaultConnection` está vacío en `appsettings.json`, construye la ruta por defecto bajo la carpeta de datos del usuario (`%AppData%/SubscriptionManager/data.db`) y crea el directorio si no existe; si hay un valor configurado, lo respeta tal cual, sin tocarlo.

### `Infrastructure/Persistence/DatabaseMigrationService.cs`

Invocado por `Program.cs` justo antes de `app.Run()` (salvo en el entorno `"Testing"`). Si `context.Database.GetPendingMigrations()` no está vacío, copia el fichero `.db` existente a una carpeta `backups/` junto a él (con marca de tiempo en el nombre, usando el `TimeProvider` inyectado) antes de aplicar las migraciones, y borra las copias más allá de las 10 más recientes. Si el fichero `.db` todavía no existe (primer arranque) o no hay ninguna migración pendiente, no hace copia — solo migra, o no hace nada.

### `Infrastructure/Persistence/Configurations/*.cs`

Un `IEntityTypeConfiguration<T>` por entidad — el equivalente de Fluent API a las data annotations, usado en vez de atributos para que `Domain/Entities/` se mantenga libre de preocupaciones de persistencia. Aquí es donde se declaran las longitudes de columna, la colación `NOCASE` detrás de la unicidad sin distinguir mayúsculas, los índices únicos, la precisión decimal, y los dos comportamientos `OnDelete` (`RESTRICT` para `Category → Subscription`, `CASCADE` para `Subscription → PriceHistory`) — ver [Base de Datos: Relaciones](../Database/Database.es.md#-relaciones) para por qué se elegió cada uno.

### `Migrations/`

Generados por `dotnet ef migrations add` — nunca editados a mano. Cada par de ficheros `*.cs`/`*.Designer.cs` es un cambio de esquema; se aplican solos al arrancar la app de verdad, vía `DatabaseMigrationService` (ver arriba) — ya no hace falta `dotnet ef database update` a mano salvo que quieras aplicarlas sin arrancar la API. `SubscriptionManagerDbContextModelSnapshot.cs` es el registro de EF Core del esquema resultante, usado para calcular el diff de la siguiente migración.

---

<p align="center"><sub>Última actualización: 2026-11-21</sub></p>

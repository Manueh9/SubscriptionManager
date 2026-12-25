# 🔬 Guía de Código — `Infrastructure/`

[← Índice](./CodeGuide.es.md)

Cuatro ficheros directamente bajo `Infrastructure/` (los dos manejadores de excepciones, `SpanishProblemDetails` y `StartupSecurity`). Lo que cuelga de `Infrastructure/Persistence/` se explica aparte, en [Persistence.es.md](./Persistence.es.md).

---

## `ArgumentExceptionHandler.cs`

```csharp
public class ArgumentExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ArgumentException)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Petición no válida.",
            Detail = exception.Message
        }, cancellationToken);

        return true;
    }
}
```

`IExceptionHandler` es una interfaz de ASP.NET Core con un único método, `TryHandleAsync`. El middleware `UseExceptionHandler()` (registrado en `Program.cs`), cuando algo lanza una excepción sin capturar, prueba cada `IExceptionHandler` registrado **en el orden en que se registraron**, llamando a su `TryHandleAsync`, hasta que uno devuelva `true` (significa "yo me encargo de esto") o se acaben — si ninguno la reclama, la petición termina en un `500` genérico.

- `if (exception is not ArgumentException) return false;` — el patrón `is not T` comprueba el tipo en tiempo de ejecución; si la excepción no es (ni hereda de) `ArgumentException`, este manejador dice "esto no es para mí" devolviendo `false`, y el middleware pasa al siguiente manejador registrado. Importante: `ArgumentOutOfRangeException` **hereda** de `ArgumentException`, así que este `if` también la atrapa — de ahí que tanto `RecurringExpense.ChangeStatus` (que lanza `ArgumentOutOfRangeException`) como `RecurringExpense.EnsureIsValid` (que lanza `ArgumentException` directamente) acaben los dos aquí.
- `httpContext.Response.StatusCode = ...` — fija el código de estado HTTP de la respuesta a mano.
- `WriteAsJsonAsync(new ProblemDetails {...}, cancellationToken)` — serializa un objeto `ProblemDetails` (el formato estándar RFC 7807 — `status`/`title`/`detail`) y lo escribe como cuerpo de la respuesta, en JSON. `Detail = exception.Message` reutiliza directamente el mensaje de la excepción C# original como explicación legible del error. Por eso las entidades de `Domain/` (ver [Domain.es.md](./Domain.es.md)) escriben sus mensajes de validación **a mano, en español**, en vez de usar los helpers cortos de .NET (`ArgumentException.ThrowIfNullOrWhiteSpace`, etc.) — esos helpers generan el mensaje en inglés, y es justo este `Detail = exception.Message` el que lo expondría tal cual a quien consuma la API.
- `return true;` — "ya está manejado, no sigas probando otros manejadores ni dejes que esto se convierta en un 500".

---

## `DbUpdateExceptionHandler.cs`

```csharp
public class DbUpdateExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DbUpdateException dbUpdateException || !dbUpdateException.IsConstraintViolation())
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;

        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Conflicto.",
            Detail = "La petición entra en conflicto con el estado actual de los datos (p. ej. un registro todavía referenciado por otro, o un duplicado)."
        }, cancellationToken);

        return true;
    }
}
```

Mismo patrón que el anterior, con dos diferencias importantes:

- **La comprobación es doble**: `exception is not DbUpdateException dbUpdateException` usa el patrón de **asignación por patrón** de C# — si la comprobación de tipo pasa, el resultado queda disponible como la variable `dbUpdateException` (tipada ya como `DbUpdateException`, sin necesidad de un cast aparte) para usarla en el resto del método. El `||` encadena una segunda condición: aunque sí sea un `DbUpdateException`, **solo** se reclama si además `IsConstraintViolation()` (ver `DbUpdateExceptionExtensions.cs` más abajo) devuelve `true`. Esto es deliberado: EF Core lanza `DbUpdateException` para **cualquier** fallo al guardar, no solo por una restricción violada — por ejemplo, un bloqueo temporal de SQLite bajo escrituras concurrentes también es un `DbUpdateException`, pero **no** es un conflicto de datos; si se tratara igual, un error transitorio de infraestructura se le reportaría al cliente como "esto ya existe", que sería mentira.
- Si no es una violación de restricción genuina, este manejador devuelve `false` igualmente — la excepción sigue sin reclamar, y como no hay un tercer manejador registrado, acaba siendo un `500` real (correcto: un bloqueo transitorio de base de datos es un fallo del servidor, no un error del cliente).
- El mensaje de `Detail` aquí es genérico (no reutiliza `exception.Message`, al contrario que el manejador anterior) porque el mensaje real de una `DbUpdateException`/`SqliteException` suele incluir detalles técnicos de SQL poco útiles para quien consume la API.

---

## `SpanishProblemDetails.cs`

```csharp
public static class SpanishProblemDetails
{
    public static void Customize(ProblemDetailsContext context)
    {
        context.ProblemDetails.Title = context.ProblemDetails.Status switch
        {
            StatusCodes.Status400BadRequest => "Petición no válida.",
            StatusCodes.Status404NotFound => "No encontrado.",
            StatusCodes.Status409Conflict => "Conflicto.",
            _ => context.ProblemDetails.Title
        };

        if (context.ProblemDetails is ValidationProblemDetails validationProblemDetails)
        {
            validationProblemDetails.Errors = validationProblemDetails.Errors
                .ToDictionary(error => ToCamelCase(error.Key), error => error.Value);
        }
    }

    private static string ToCamelCase(string value) =>
        string.IsNullOrEmpty(value) ? value : string.Concat(char.ToLowerInvariant(value[0]), value[1..]);
}
```
Se registra en `Program.cs` como `options.CustomizeProblemDetails = SpanishProblemDetails.Customize;` — ASP.NET Core llama a este método justo antes de escribir **cualquier** `ProblemDetails` que genere él mismo (nunca los que escriben a mano los dos manejadores de arriba, que no pasan por aquí). Dos cosas distintas, ambas necesarias porque el framework genera sus propios textos en inglés y en PascalCase por defecto:

- **El `Title`**, con un `switch` sobre el código de estado — traduce los que de verdad puede generar la app (`400` de la validación automática de modelo, `404` de un `NotFound()` sin cuerpo, `409` desde la Fase 7 — `DemoController.Post` es el primer `Problem(statusCode: 409, ...)` de todo el proyecto que pasa por aquí); cualquier otro código deja el `Title` tal cual venía (la rama `_ => context.ProblemDetails.Title`).
- **Las claves del diccionario `Errors`**, solo cuando el `ProblemDetails` es en realidad un `ValidationProblemDetails` (el patrón `is ValidationProblemDetails validationProblemDetails` de nuevo). Por defecto, esas claves son el nombre del parámetro C# tal cual (`"BillingCycle"`, en PascalCase) — inconsistente con el resto del JSON de la API, que es camelCase. `ToDictionary(...)` reconstruye el diccionario entero con las mismas claves pasadas por `ToCamelCase` (bajar la primera letra); hace falta reconstruirlo porque no se pueden renombrar las claves de un diccionario ya existente una a una, solo quitar y volver a poner.
- `ToCamelCase` es deliberadamente simple (solo baja la primera letra) — suficiente para los nombres de campo de este proyecto (`BillingCycle`, `NewStatus`...), sin intentar replicar toda la lógica de la política de nombres de System.Text.Json para casos más raros (siglas, etc.) que aquí no se dan.

---

## `StartupSecurity.cs`

```csharp
public static class StartupSecurity
{
    private static readonly string[] AllowedHosts = ["localhost", "127.0.0.1", "::1", "[::1]"];

    public static void EnsureLoopbackOnly(IEnumerable<string> urls)
    {
        foreach (var url in urls)
        {
            var host = BindingAddress.Parse(url).Host;

            if (!AllowedHosts.Contains(host, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"La aplicación solo puede escuchar en localhost/127.0.0.1, no en '{host}' " +
                    $"(URL configurada: '{url}'). Revisa ASPNETCORE_URLS o launchSettings.json.");
            }
        }
    }
}
```

- `AllowedHosts` es un array **estático y de solo lectura** (`private static readonly`) — se crea una sola vez, compartida por todas las llamadas; no tiene sentido que cada llamada reconstruya la misma lista de cuatro strings.
- `["localhost", "127.0.0.1", "::1", "[::1]"]` — sintaxis de **colección simplificada** de C# reciente (equivalente a `new string[] { ... }`, pero sin repetir el tipo). Incluye tanto `"::1"` como `"[::1]"` porque, según el formato exacto de la URL de entrada, `BindingAddress` puede devolver la dirección IPv6 de loopback con o sin los corchetes — se cubren las dos formas por seguridad, en vez de asumir cuál usa.
- `public static void EnsureLoopbackOnly(IEnumerable<string> urls)` — un método **estático** (no hace falta instanciar `StartupSecurity` para usarlo; de hecho, la clase entera es `static`, así que ni se podría) que recibe cualquier colección de strings (`IEnumerable<string>` acepta tanto un `List<string>` como el `ICollection<string>` real de `app.Urls`).
- `BindingAddress.Parse(url).Host` — `BindingAddress` es una clase de Kestrel (no de `System.Uri`) pensada justamente para interpretar las URLs de escucha de ASP.NET Core, incluidos casos especiales que `System.Uri` no entendería, como `http://*:5000` (escuchar en "cualquier interfaz", con `*` literal) o `http://+:5000` — se usa deliberadamente esta clase en vez de `new Uri(url)` para que esos wildcards se reconozcan correctamente como "no es loopback" en vez de hacer que el `Uri` normal lance una excepción de formato al intentar parsearlos.
- `AllowedHosts.Contains(host, StringComparer.OrdinalIgnoreCase)` — comparación de strings que ignora mayúsculas/minúsculas (`"LOCALHOST"` también valdría, aunque en la práctica nunca se escriba así).
- Si el host no está en la lista permitida, lanza `InvalidOperationException` con un mensaje en español, explicando exactamente qué URL fue el problema y dónde mirar para arreglarlo. Esta excepción **no la captura nadie** — se propaga hasta la terminal donde se ejecutó `dotnet run`, y el proceso termina ahí mismo, sin llegar a `app.Run()`. Es intencional: un fallo de seguridad de este tipo debe **impedir el arranque**, no solo registrarse como un aviso que podría pasar desapercibido.

Se llama desde `Program.cs` justo después de `builder.Build()`, pasándole `app.Urls` — ver [CodeGuide.es.md](./CodeGuide.es.md#-programcs-línea-a-línea) para el contexto completo de cuándo exactamente se ejecuta esto dentro de la secuencia de arranque.

# 🔬 Guía de Código — `Imports/`

[← Índice](./CodeGuide.es.md)

La capa de sesión del importador (apartado 9.9) — distinta de `Import/` (el motor puro, apartado 9 entero, documentado en [Import.es.md](./Import.es.md)) a propósito: aquí vive todo lo que **no** es una función pura, porque de verdad necesita estado (una sesión que dura varias peticiones HTTP) y una dependencia externa (`IMemoryCache`). `Import/` nunca sabe que existe una sesión; `Imports/` nunca reimplementa ninguna lógica de detección, solo la orquesta.

---

## `ImportedFile.cs` / `ImportSession.cs`

```csharp
public sealed class ImportedFile
{
    public required string Id { get; init; }
    public required string FileName { get; init; }
    public required byte[] Content { get; init; }
    public required FileAnalysisResult Analysis { get; set; }
}

public sealed class ImportSession
{
    public required string Id { get; init; }
    public List<ImportedFile> Files { get; } = [];
}
```

`ImportedFile.Content` guarda los bytes crudos del fichero, tal cual los subió el usuario — nunca se escriben en disco (apartado 9.2), solo se quedan en memoria mientras dure la sesión. Hace falta conservarlos porque `PUT /api/imports/{id}/files/{fileId}/mapping` (mini-fase G3) necesita volver a llamar a `FileAnalysis.Analyze` con una hoja o una asignación distintas — sin los bytes originales, habría que pedirle al usuario que subiera el fichero otra vez solo para corregir una columna.

`Analysis` es mutable (`set`, no solo `get`) por la misma razón: corregir la asignación no crea un `ImportedFile` nuevo, sustituye el resultado del análisis del que ya existía, dentro de la misma sesión.

Dos clases, no `record`: una sesión es, por naturaleza, algo que cambia con el tiempo (se le añaden ficheros, se corrige su asignación) — un `record` con igualdad por valor no pintaría nada aquí, lo que importa es la identidad del objeto que vive dentro de la caché.

---

## `ImportSessionStore.cs`

```csharp
public class ImportSessionStore(IMemoryCache cache)
{
    private static readonly TimeSpan SlidingExpiration = TimeSpan.FromMinutes(30);

    public ImportSession Create() { ... }
    public ImportSession? Get(string id) => cache.Get<ImportSession>(CacheKey(id));
    public void Remove(string id) => cache.Remove(CacheKey(id));
}
```

El apartado 9.9 entero, en una clase pequeña: sesiones en `IMemoryCache`, caducidad deslizante de 30 minutos, nunca en disco ni en la base de datos.

**No hay ningún método `Save` o `Update`.** `IMemoryCache` guarda la referencia al objeto `ImportSession` directamente (no lo serializa ni lo copia) — así que `store.Get(id).Files.Add(...)` ya modifica el mismo objeto que está dentro de la caché, sin que haga falta volver a guardarlo. Esto también es lo que hace que la caducidad sea "deslizante" sin ningún código adicional: `IMemoryCache.Get` reinicia por su cuenta la cuenta atrás de la entrada cada vez que se lee, así que cualquier endpoint que llame a `Get` para encontrar la sesión ya la mantiene viva otros 30 minutos, sin que `ImportSessionStore` tenga que llevar la cuenta de nada.

`Get` devuelve `null` si la sesión no existe o ya caducó — "si caduca, la API devuelve 404 con el mensaje 'La importación ha caducado...'" (apartado 9.9) es trabajo de quien llama (el controller, mini-fase G2), no de este store: aquí solo se responde "¿existe esto ahora mismo o no?".

**Registro en `Program.cs`:**
```csharp
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ImportSessionStore>();
```
`AddSingleton`, no `AddScoped`: el propio `IMemoryCache` ya es un singleton de la aplicación (vive mientras dure el proceso), y `ImportSessionStore` no guarda ningún estado propio aparte de esa referencia — no hay ningún motivo para crear una instancia nueva en cada petición.

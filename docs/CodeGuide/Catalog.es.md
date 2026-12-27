# 🔬 Guía de Código — `Catalog/`

[← Índice](./CodeGuide.es.md)

El catálogo de ~33 servicios españoles conocidos (apartado 10) — datos de referencia de solo lectura, nunca guardados en la base de datos. Cargado en memoria al arrancar (mini-fase A) y expuesto por `GET /api/catalog`/`GET /api/catalog/{id}` (mini-fase B, apartado 7.3). Desde la mini-fase C, `RecurringExpensesController` también llama a `FindById` para rellenar los campos que falten en `POST /api/expenses` cuando llega `catalogId` (apartado 10.4) — ver [Controllers.es.md](./Controllers.es.md). Un cuarto consumidor, añadido más tarde con el importador de extractos (Fase 4, apartado 9.6): `Import/CatalogMatching.cs` usa tanto `CatalogItem.BankPatterns` como `CatalogKindHint.BankPatterns` para reconocer qué servicio/tipo es probablemente un movimiento bancario detectado, durante el reconocimiento automático de cobros recurrentes — ver [Import.es.md](./Import.es.md).

---

## `CatalogNotice.cs` / `CatalogItem.cs` / `CatalogKindHint.cs` / `CatalogDocument.cs`

```csharp
public sealed record CatalogItem(
    string Id, string Name, IReadOnlyList<string> Aliases, ExpenseKind Kind,
    int IntervalCount, IntervalUnit IntervalUnit, AmountMode AmountMode,
    int? ActiveMonths, CatalogNotice? Notice, bool SuggestIfMissing,
    string AccentColor, string Icon, IReadOnlyList<string> BankPatterns,
    bool Verified = true);
```
El modelo en C# del JSON del apartado 10.1, en cuatro ficheros — como el resto del proyecto, un `record` por tipo. `Verified` tiene un valor por defecto (`true`) a propósito: el apartado 10.3 solo nombra como "sin contrastar" un puñado de elementos concretos (Amazon, los organismos de recaudación de impuestos, las comunidades de propietarios, las aseguradoras, los gimnasios, las compañías de agua, y Digi/Simyo/Finetwork dentro de `fibra-movil`) — todo lo demás ya está confirmado contra una fuente pública, así que el JSON solo necesita escribir `"verified": false` en los que no lo están; los confirmados simplemente omiten el campo y heredan `true`. Esto funciona porque la deserialización por constructor de `System.Text.Json` (ver más abajo) sí respeta los valores por defecto de los parámetros cuando una propiedad falta en el JSON — no hay que repetir `"verified": true` en 20 elementos.

`CatalogDocument` es la forma del fichero entero (`{ version, items, kindHints }`); se llama así, y no `Catalog` a secas, para no chocar de nombre con el propio espacio de nombres `SubscriptionManager.API.Catalog` ni con `CatalogService` — los tres significan cosas distintas (la carpeta/espacio de nombres, el fichero cargado, el servicio que lo carga) y cada uno tiene su propio nombre.

`CatalogKindHint` no tiene `Id` ni `Name` — a diferencia de `CatalogItem`, un `kindHint` nunca identifica un servicio concreto, solo "si el concepto bancario coincide con uno de estos patrones, es casi seguro un gasto de este `Kind`, con estos valores por defecto" (apartado 10.1: una aseguradora puede ser el seguro de hogar o el del coche — el patrón dice "seguro", no cuál).

---

## `catalog.es.json`

El propio fichero de datos — los 33 elementos del apartado 10.2 más los dos `kindHints` del apartado 10.1 (seguros e impuestos), transcritos literalmente de la tabla de la especificación. No es código C#, pero vive en esta carpeta porque es, literalmente, el recurso que `CatalogService` carga.

### Los campos que la tabla de la especificación no nombra directamente

- **`activeMonths`**: la especificación solo dice, en la columna "Otros", "meses: septiembre a junio" para `colegio` y `extraescolares` — la máscara de bits que corresponde a esa frase (bit 0 = enero) es `3903` (enero-junio + septiembre-diciembre), la misma que ya se usaba en el ejemplo de las extraescolares del apartado 5.3 (ver [Calculation.es.md](./Calculation.es.md)).
- **`notice`**: solo los cinco elementos `seguro-*` lo llevan (`{ "amount": 1, "unit": "Month" }`) — el apartado 10.1 dice explícitamente que el preaviso "solo se rellena en los seguros".
- **`aliases`**: vacío (`[]`) en los 33 — la tabla del apartado 10.2 no da ningún alias explícito para ningún elemento; inventar unos cuantos "porque parecen razonables" (p. ej. "Max" para `hbo-max`) habría sido añadir datos que la especificación no pidió.
- **`icloud`** tiene `bankPatterns: []` — la propia tabla lo explica: "(ninguno: los cargos de Apple van a `apple`)", porque Apple cobra todas sus suscripciones con el mismo concepto genérico.
- Los elementos `seguro-hogar`, `seguro-coche`, `seguro-vida`, `seguro-mascota` también tienen `bankPatterns: []` — su tabla dice "(vía `kindHints`)": se detectan por el `kindHint` de `Insurance`, no por un patrón propio (solo `seguro-salud` tiene patrones reales, porque esas aseguradoras son sobre todo de salud — apartado 10.2, nota al pie de la tabla).

---

## `CatalogService.cs`

```csharp
public sealed class CatalogService
{
    public CatalogDocument Document { get; }

    public CatalogService() => Document = Load();

    private static CatalogDocument Load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .SingleOrDefault(name => name.EndsWith("catalog.es.json", StringComparison.Ordinal))
            ?? throw new InvalidOperationException(...);

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();

        return JsonSerializer.Deserialize<CatalogDocument>(json, JsonOptions) ?? throw new InvalidOperationException(...);
    }
}
```
Registrado como `Singleton` en `Program.cs` (`builder.Services.AddSingleton<CatalogService>()`) — se carga **una vez**, en el constructor, la primera vez que el contenedor de DI lo necesita, y esa misma instancia de `CatalogDocument` se reutiliza durante toda la vida de la app (apartado 10.1: "cargado una vez al arrancar"). No hace falta `async`/`await` en ningún sitio: leer 33 elementos de un recurso ya embebido en el propio ejecutable es prácticamente instantáneo, muy distinto de una consulta a una base de datos.

`GetManifestResourceNames().SingleOrDefault(name => name.EndsWith(...))`, en vez de pedir el recurso por su nombre completo escrito a mano (`"SubscriptionManager.API.Catalog.catalog.es.json"`), busca por coincidencia de sufijo. Es deliberadamente más robusto: el nombre completo de un recurso embebido lo arma MSBuild a partir del namespace por defecto del proyecto más la ruta del fichero — si alguna vez cambiara el espacio de nombres raíz, un nombre escrito a mano dejaría de encontrarlo en silencio (el método lanzaría su propia excepción, pero solo al arrancar, no en tiempo de compilación).

### El escollo real: `.es.` en el nombre del fichero parece una cultura

El `.csproj` necesita esto, y no basta con `<EmbeddedResource Include="Catalog/catalog.es.json" />`:
```xml
<Content Remove="Catalog/catalog.es.json" />
<EmbeddedResource Include="Catalog/catalog.es.json" WithCulture="false" />
```
Sin `WithCulture="false"`, el `catalog.es.json` **no aparecía embebido en el ensamblado principal en absoluto** — MSBuild usa la misma convención de nombres que los ficheros `.resx` de satélite (`Textos.es.resx` → una traducción al español de `Textos.resx`) para decidir si un recurso pertenece a una cultura concreta, y `"catalog.es.json"` encaja en ese patrón: `catalog` + cultura `es` + extensión `json`. El resultado real (comprobado con `dotnet build -v:normal` y mirando la línea de `csc`) era un recurso `SubscriptionManager.API.Catalog.catalog.json` — sin el `.es.` — compilado dentro de un **ensamblado satélite aparte**, `bin/Debug/net10.0/es/SubscriptionManager.API.resources.dll`, no dentro del `.dll` principal. `GetManifestResourceNames()` sobre el ensamblado principal no encontraba nada, y `CatalogService` lanzaba su excepción al arrancar. `WithCulture="false"` le dice a MSBuild, explícitamente, "este recurso no tiene cultura, trátalo como un fichero normal" — y el nombre del fichero (con su `.es.` intacto, tal cual pide el apartado 10.1) se queda sin tocar. El test `CatalogServiceTests.Load_ReadsTheEmbeddedResource...` es justo el que detectó este problema en la práctica — antes de esa prueba, nada habría avisado de que el recurso se estaba compilando, pero en el sitio equivocado.

`Content Remove` evita, aparte, que el mismo fichero se copie **también** a la carpeta de salida como un fichero suelto — sin él, el `.json` existiría en dos sitios a la vez (embebido, y como copia física junto al ejecutable), cuando la especificación pide justamente lo contrario ("embebido como recurso... no va en la base de datos", y por extensión, no necesita vivir como fichero aparte).

Un segundo constructor, `internal CatalogService(CatalogDocument document)`, existe solo para los tests (ver `InternalsVisibleTo` en el `.csproj`) — permite construir un `CatalogService` sobre un `CatalogDocument` fabricado a mano, en vez del real. Hace falta porque el catálogo real no tiene ningún `alias` relleno en ningún elemento: sin este constructor, no habría forma de probar la coincidencia por alias de `Search` (más abajo), ni el límite de 10 resultados con un conjunto de datos controlado.

### `Search(string? query)` y `FindById(string id)` (apartado 7.3)

```csharp
public IReadOnlyList<CatalogItem> Search(string? query)
{
    if (string.IsNullOrWhiteSpace(query)) { return Document.Items; }

    var normalizedQuery = Normalize(query);

    return Document.Items
        .Where(item => Normalize(item.Name).Contains(normalizedQuery) || item.Aliases.Any(alias => Normalize(alias).Contains(normalizedQuery)))
        .Take(MaxSearchResults)
        .ToList();
}
```
"Busca por nombre y alias... Máximo 10 resultados. Sin `q`, devuelve todo" (apartado 7.3) — las dos frases son reglas distintas, no una excepción de la otra: el límite de 10 solo se aplica **dentro** de la rama de búsqueda; sin `q` (o con un `q` en blanco — `string.IsNullOrWhiteSpace`, no solo `IsNullOrEmpty`, para que `"   "` cuente igual que no mandar nada) se devuelven los 33 sin recortar, antes de llegar siquiera a construir `normalizedQuery`.

```csharp
private static string Normalize(string value) =>
    string.Concat(value.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
        .ToUpperInvariant();
```
"Sin distinguir mayúsculas ni tildes" (apartado 7.3) — `ToUpperInvariant()` resuelve lo primero. Lo segundo necesita un paso más: `string.Normalize(NormalizationForm.FormD)` **descompone** cada letra con tilde en dos caracteres separados — la letra base, más una marca de acento aparte (un "*combining character*", categoría Unicode `NonSpacingMark`) — en vez de mantenerla como un único carácter acentuado. Quedándose solo con los caracteres que **no** son esa categoría, el resultado es el texto original pero sin ningún acento, carácter a carácter. Esta es, literalmente, la misma normalización que describe el apartado 10.1 para comparar `bankPatterns` contra un concepto bancario real ("se comparan con el concepto normalizado, mayúsculas, sin tildes") — reutilizada aquí porque la regla de búsqueda del apartado 7.3 pide exactamente lo mismo.

`FindById` es mucho más simple — comparación exacta (`StringComparison.OrdinalIgnoreCase`, por si acaso llega con mayúsculas distintas) contra el `id`, no contra el nombre; la especificación no pide normalizar acentos aquí porque los `id` del catálogo (`netflix`, `seguro-hogar`...) ya están pensados para escribirse siempre igual, no para que el usuario los teclee a mano.

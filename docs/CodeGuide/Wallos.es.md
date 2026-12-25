# 🔬 Guía de Código — `Wallos/`

[← Índice](./CodeGuide.es.md)

El motor de mapeo de la importación desde Wallos (apartado 11.2) — Fase 6, mini-fases C y D. Pura, sin acceso a la base de datos ni al catálogo salvo para leerlo (`CatalogDocument`, ya cargado) — igual que `Import/` en la Fase 4: esta carpeta solo sabe **interpretar** el JSON de Wallos; los dos endpoints (`WallosImportController.cs`, mini-fase D) viven en `Controllers/`, documentados en [Controllers.es.md](./Controllers.es.md).

**Pendiente de verificación, aunque el código y los endpoints ya están completos**: el apartado 11.2 pide explícitamente verificar este mapeo contra un fichero exportado de verdad desde una instancia real de Wallos, anonimizado como fixture de test — hasta entonces, todo esto trabaja sobre fixtures sintéticos construidos a mano a partir de la letra de la especificación (la misma decisión ya tomada para la Fase 4 con los extractos bancarios, ver el Roadmap).

---

## `WallosRawSubscription.cs` / `WallosJsonParsing.cs`

```csharp
public sealed record WallosRawSubscription(
    string? Name, string? Price, string? Currency, string? PaymentCycle, string? Cycle, string? Frequency,
    string? NextPayment, string? State, string? Active, bool? Inactive, string? Notes, string? Url, string? Category);

public static class WallosJsonParsing
{
    public static IReadOnlyList<WallosRawSubscription> Parse(JsonElement root) { ... }
}
```

**Primera pasada, sin interpretar nada todavía.** `WallosRawSubscription` guarda cada campo tal cual viene en el JSON — ni el importe se convierte a `decimal`, ni el ciclo a `IntervalCount`/`IntervalUnit`, ni la fecha a `DateOnly`. Esa interpretación es trabajo de los demás ficheros de esta carpeta (`WallosAmountMapping`, `WallosCycleMapping`...); `WallosJsonParsing` solo decide **de dónde** sale cada valor, nunca **qué significa**.

**Dos formatos de Wallos, una sola forma interna.** El apartado 11.2 describe el formato A (claves legibles: `Name`, `Payment Cycle`...) y el B (filas de base de datos: `name`, `cycle`, `frequency`...) como si fueran documentos distintos — pero `WallosRawSubscription` los aplana a un único conjunto de campos, cada uno con sus claves candidatas de ambos formatos (`GetString(element, "Name", "name")`). Quien llama no necesita saber en absoluto qué formato tenía el JSON original.

**`PaymentCycle` (formato A) y `Cycle`/`Frequency` (formato B) nunca llegan los dos a la vez rellenos** — un mismo JSON de Wallos usa un formato u otro, nunca una mezcla. `WallosCycleMapping.Resolve` decide cuál mirar simplemente comprobando cuál de los dos no es `null`.

**Las claves se buscan a mano, sin usar `JsonElement.TryGetProperty`.** El método oficial de `System.Text.Json` para buscar una propiedad es sensible a mayúsculas — pero el apartado 11.2 dice explícitamente "claves sin distinguir mayúsculas", y aclara por qué: estas claves "están sacadas de herramientas de terceros que importan desde Wallos", así que ni siquiera hay una única fuente de verdad sobre cómo deberían capitalizarse. `TryGetProperty` (el método privado de este fichero, no el de `JsonElement`) recorre `EnumerateObject()` comparando con `StringComparison.OrdinalIgnoreCase`.

**`GetString` acepta números/booleanos JSON, no solo cadenas.** Un campo como `Price` podría venir como `"12.99"` (cadena) o `12.99` (número JSON), dependiendo de qué exportó la herramienta de turno — `GetRawText()` para los números conserva el texto exacto tal cual estaba en el JSON, que es justo lo que `WallosAmountMapping`/`WallosCycleMapping` necesitan para seguir parseando después.

**Una forma no reconocida da una lista vacía, nunca una excepción.** Ni un array ni un objeto con `subscriptions` → `Parse` devuelve `[]`. Es una decisión deliberada: un JSON realmente corrupto o de una herramienta completamente distinta no debería tirar abajo la vista previa entera (mini-fase D), simplemente no encuentra nada que importar.

---

## `WallosAmountMapping.cs`

**Reutiliza `Import/AmountParsing.TryParseAmountText` de la Fase 4**, con `'.'` fijo como separador decimal — a diferencia del importador bancario, aquí no hay una columna entera de valores sobre la que votar el separador (apartado 9.5); Wallos es una herramienta de origen anglosajón, así que `.` como decimal es la hipótesis más razonable sin más contexto.

**El importe nunca se convierte entre monedas — "se importa el numero tal cual".** La detección de moneda (símbolo `€`/`$`/`£`/`¥` en el propio texto, un código de 3 letras tipo `USD`, o el campo `currency` explícito del formato B) solo decide **el aviso**, nunca el valor numérico que se guarda. Sin ninguna señal de moneda en absoluto (ni símbolo, ni código, ni campo `currency`), no hay aviso — se asume EUR por ausencia de evidencia de lo contrario.

**El campo `currency` explícito gana siempre sobre lo que diga el propio texto del precio** — es una señal más fiable (un campo dedicado del formato B) que tener que adivinar a partir de un símbolo suelto.

---

## `WallosCycleMapping.cs`

**Los nombres de ciclo del formato A se comparan en minúsculas, uno a uno** (`"daily"`, `"weekly"`... hasta `"semi-annual"`/`"semiannual"`, aceptando ambas grafías) **antes de intentar el patrón `"Every N ..."`** — los nombres fijos son más específicos y no necesitan expresión regular alguna.

**El plural se quita con `TrimEnd('s')`, no con una lista de formas singular/plural por separado.** Tanto el patrón `"Every N Months"` como el `cycle` del formato B (`"months"`, `"days"`...) necesitan reconocer la unidad sin que importe si viene en singular o plural — un único `TryParseUnitWord` compartido por los dos caminos evita duplicar la lista de unidades dos veces.

**Un ciclo no reconocido — de cualquiera de los dos formatos, o sencillamente ausente — cae siempre en el mismo resultado**: `(1, Month, "Ciclo no reconocido: revísalo")`. Así la interfaz (mini-fase D) tiene un valor por defecto razonable que mostrar y editar, en vez de un gasto sin intervalo alguno.

---

## `WallosDateParsing.cs`

**Sin ninguna heurística de ambigüedad día/mes como la del importador bancario** (apartado 9.5) — aquí no hay una columna de fechas sobre la que votar un orden, solo una fecha por suscripción. Prueba, en orden, ISO (`yyyy-MM-dd`, la forma más probable de un export "de fila de base de datos" como el formato B), el formato día-primero que asume el resto de la app por defecto, y por último mes-primero como última red de seguridad para un export en inglés. **Este orden es una hipótesis razonada, no un hecho verificado** — exactamente lo que la verificación pendiente contra un fichero real (nota al principio de esta página) debería confirmar o corregir.

---

## `WallosStatusMapping.cs`

**Las tres señales (`State`, `Active`, `inactive`) se comprueban de forma independiente, cada una capaz de decidir `Cancelled` por sí sola** — tal cual dice el apartado 11.2 ("si `State` no es 'Enabled', si `Active` no es 'Yes', o si `inactive` es verdadero"), sin ningún orden de prioridad entre ellas: basta con que una sola diga "cancelado" para que el resultado sea `Cancelled`.

**Un campo ausente (`null`) nunca decide nada por sí mismo.** Solo un valor presente que no coincide con lo esperado (`State` presente pero distinto de `"Enabled"`, por ejemplo) cuenta como señal de cancelación — si el campo directamente no viene en el JSON, se ignora, no se interpreta como "cancelado por omisión".

---

## `WallosKindMapping.cs`

**Coincidencia exacta (tras normalizar), no la búsqueda por subcadena de `CatalogService.Search`.** `CatalogService.Search` está pensada para una persona escribiendo una consulta parcial en un buscador — "net" encontraría "Netflix", lo cual está bien ahí, pero sería un falso positivo aquí: un gasto que el usuario llamó "Mi cuenta de Internet" no debería terminar emparejado con ningún servicio del catálogo solo por una coincidencia parcial de texto. Por eso este fichero compara el nombre completo, ya normalizado con `Import/TextNormalization.Normalize` (minúsculas, sin tildes — la misma normalización que ya usa el importador bancario), contra el nombre **completo** de cada elemento del catálogo o contra uno de sus alias, nunca una subcadena.

**`AccentColor`/`Icon` salen `null` cuando no hay coincidencia de catálogo — nunca con un valor por defecto propio.** `RecurringExpense` ya sabe resolver un color/icono por defecto a partir del `Kind` (`DefaultsByKind`, usado también por un alta manual sin catálogo) — repetir esa misma tabla aquí sería una segunda copia que, con el tiempo, podría dejar de coincidir con la primera. La mini-fase D, al confirmar la importación, simplemente no pasará ningún valor para esos dos campos cuando vengan `null`, y el constructor de `RecurringExpense` hará el resto.

**La categoría de Wallos solo reconoce `"tax"`, no también `"impuesto"` — a propósito, no un descuido.** El apartado 11.2 lista explícitamente `"insurance"`/`"seguro"` y `"utilities"`/`"suministro"` (un término en inglés y otro en español para cada uno), pero para impuestos solo da `"tax"`, sin equivalente en español. Se ha implementado tal cual dice la letra de la especificación, sin añadir un término que no pidió — si la verificación contra un fichero real (nota al principio de esta página) revela que Wallos sí usa alguna variante en español, se amplía entonces, con evidencia real delante en vez de una suposición.

---

## `WallosImportCandidate.cs` / `WallosImportMapping.cs`

```csharp
public static class WallosImportMapping
{
    public static IReadOnlyList<WallosImportCandidate> ParseAndMap(JsonElement root, CatalogDocument catalog) =>
        WallosJsonParsing.Parse(root).Select(raw => Map(raw, catalog)).ToList();

    public static WallosImportCandidate Map(WallosRawSubscription raw, CatalogDocument catalog) { ... }
}
```

**`ParseAndMap` es la única función que la mini-fase D necesitará llamar.** Ata el parseo del JSON (`WallosJsonParsing`) con el mapeo de cada campo (los demás ficheros de esta carpeta), produciendo directamente la lista de candidatos con sus avisos — exactamente lo que un endpoint de vista previa (`POST /api/import/wallos/preview`) tendría que devolver, sin que el controller necesite conocer ningún detalle de cómo se llega hasta ahí.

**Los avisos se acumulan en una lista por candidato, no se devuelven como un único mensaje.** Un mismo elemento podría tener, a la vez, un importe en otra moneda y un ciclo no reconocido — la interfaz necesita poder mostrar los dos, no solo el primero que se encontrara.

**`Description` une notas y URL con un salto de línea, en ese orden, saltándose el que esté vacío o ausente** — "notas y URL unidas" (apartado 11.2) no especifica más, así que se ha elegido el orden más natural para leer: primero el texto libre, después el enlace.

---

## `WallosImportController.cs` — mini-fase D (cierra la Fase 6 entera)

```csharp
[ApiController]
[Route("api/import/wallos")]
public class WallosImportController(SubscriptionManagerDbContext dbContext, CatalogService catalogService) : ControllerBase
{
    [HttpPost("preview")]
    public async Task<ActionResult<WallosPreviewResponse>> Preview(IFormFile file)
    {
        // ... leer el fichero, JsonDocument.Parse (400 si falla), WallosImportMapping.ParseAndMap ...
    }

    [HttpPost("commit")]
    public async Task<ActionResult<WallosCommitResponse>> Commit(WallosCommitRequest request)
    {
        // ... un RecurringExpense por candidato elegido, dentro de una transacción ...
    }
}
```

**Sin ninguna sesión, a diferencia del importador bancario (apartado 9.9).** El flujo del apartado 11.2 — "vista previa con avisos por elemento, el usuario elige cuáles importar, y commit" — no necesita recordar nada entre las dos llamadas: `Commit` recibe la lista entera de candidatos elegidos, ya con los cambios del usuario aplicados, exactamente igual que `ImportsController.Commit` recibe `CommitDetectionRequest` completos en vez de un `detectionId` (ver [Controllers.es.md](./Controllers.es.md)). Sin nada que recordar entre peticiones, montar una sesión en `IMemoryCache` solo para esto habría sido una complejidad de más.

**`Preview` acepta el fichero como `multipart/form-data` (`IFormFile`), igual que `POST /api/imports` y `POST /api/backup/restore`.** El apartado 7 no lo deja explícito para este endpoint en concreto (sí lo deja para `backup/restore`), pero es la misma forma de "sube un fichero" que ya usan los otros dos endpoints de subida del proyecto — mantener un único patrón para "el usuario elige un fichero de su disco" es más consistente que inventar una tercera forma (por ejemplo, incrustar el JSON entero dentro de otro JSON).

**`Commit` nunca crea ningún `ChargeRecord`, a diferencia del importador bancario.** El apartado 11.2 no incluye ningún historial de cobros en el JSON de Wallos — solo una fecha de referencia (`Next Payment`) — así que no hay nada con lo que poblar cobros pasados; el motor de cálculo (Fase 2) ya sabe generar los cobros futuros a partir de `AnchorDate` sin que haga falta ningún `ChargeRecord` de partida, igual que un alta manual. La frase del apartado 11.2 "`Source = WallosImport` en lo que aplique" queda, en la práctica, sin ningún sitio donde aplicarse hoy — documentado también en la nota de diseño de `WallosImportCandidate` (mini-fase C).

**Tampoco hay ninguna fusión con un gasto ya existente**, a diferencia del commit del importador bancario (mini-fase H2 de la Fase 4). El apartado 11.2 no pide esa comprobación para Wallos — solo dice "crea los gastos elegidos" — así que no se ha inventado un comportamiento que la especificación no pidió.

**`AmountMode.Fixed` se fija a mano en el controller, no es un campo de `WallosImportCandidate`.** Wallos solo da un precio único por suscripción — nunca un rango ni una media de cobros variables — así que no hay ninguna decisión real que tomar aquí; añadir un campo `AmountMode` que siempre valdría `Fixed` habría sido un campo sin ninguna variación posible.

**El estado se restaura con `ChangeStatus`, igual que en `BackupController.Restore`** (ver [Backup.es.md](./Backup.es.md)) — el constructor de `RecurringExpense` siempre arranca en `Active`, así que un candidato `Cancelled` necesita esa llamada aparte justo después de construirlo.

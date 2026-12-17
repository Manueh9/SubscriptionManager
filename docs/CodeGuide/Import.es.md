# 🔬 Guía de Código — `Import/`

[← Índice](./CodeGuide.es.md)

El importador de extractos bancarios (apartado 9) — con diferencia, el subsistema más grande del proyecto, troceado en 8 mini-fases dentro de la Fase 4. De momento (mini-fase A) solo existe el primer escalón: convertir el fichero que sube el usuario en una cuadrícula de celdas uniforme, sin saber todavía nada de fechas, importes, cabeceras ni columnas — eso empieza en la mini-fase B.

---

## `Cell.cs` / `Spreadsheet.cs`

```csharp
public sealed record Cell(string Text, double? Number = null, DateTime? Date = null);

public enum SpreadsheetFormat { Xlsx, Xls, Csv }
public sealed record SpreadsheetSheet(string Name, IReadOnlyList<IReadOnlyList<Cell>> Rows);
public sealed record Spreadsheet(SpreadsheetFormat Format, IReadOnlyList<SpreadsheetSheet> Sheets);
```
`Cell` siempre tiene su texto (lo que se vería si se mostrara tal cual); `Number`/`Date` solo están presentes cuando la celda viene de un Excel que **ya** la tenía tipada así en el propio libro — el apartado 9.2 lo pide explícitamente ("las celdas numéricas y de fecha de Excel se conservan con su valor tipado para el paso 9.5"). Una celda de CSV nunca lleva `Number`/`Date`: el CSV no tiene tipos de celda, todo es texto plano hasta que la mini-fase B lo intente interpretar.

`Spreadsheet` es el resultado final — una lista de `SpreadsheetSheet` (una hoja, con su nombre y su cuadrícula de filas). Un CSV solo tiene una, con `Name` vacío (no existe el concepto de "hoja" en un CSV).

---

## `SpreadsheetReader.cs`

```csharp
public static Spreadsheet Read(byte[] content)
```
El punto de entrada único de la mini-fase A. Recibe los bytes crudos del fichero subido (nunca una ruta de disco — apartado 9.2: "el fichero se lee en memoria, nunca se escribe en disco") y devuelve la cuadrícula.

### Identificación del formato — por contenido, no por extensión

```csharp
internal static SpreadsheetFormat DetectFormat(byte[] content)
{
    if (content[0] == 0x50 && content[1] == 0x4B) { return SpreadsheetFormat.Xlsx; } // "PK", cabecera de un zip
    if (content[0] == 0xD0 && content[1] == 0xCF && ...) { return SpreadsheetFormat.Xls; } // firma OLE
    return SpreadsheetFormat.Csv;
}
```
Tal cual pide el apartado 9.2: un `.xlsx` es, por dentro, un fichero zip (empieza por los bytes `PK`); un `.xls` es un fichero compuesto OLE (empieza por `D0 CF 11 E0`). Cualquier otra cosa se trata como CSV — no hay una firma propia que detectar, es "lo que queda". `internal` (no `private`) porque los tests la llaman directamente, sin tener que fabricar un fichero Excel real de verdad solo para comprobar esta decisión.

### Excel: `ExcelDataReader`, tal cual pide el apartado 9.2 (nunca EPPlus)

```csharp
using var reader = ExcelReaderFactory.CreateReader(stream);
do
{
    while (reader.Read()) { /* una fila */ }
    sheets.Add(new SpreadsheetSheet(reader.Name, rows));
}
while (reader.NextResult());
```
`ExcelReaderFactory.CreateReader` ya sabe distinguir `.xlsx` de `.xls` por su cuenta (mirando el propio stream) — así que, aunque `SpreadsheetReader` ya conoce el formato por `DetectFormat`, no hace falta pasárselo; es la misma librería quien decide cómo leerlo. `reader.NextResult()` avanza a la siguiente hoja del libro — el `do...while` (no un `while` normal) garantiza que se lea al menos la primera hoja antes de preguntar si hay una siguiente.

```csharp
return reader.GetValue(column) switch
{
    DateTime date => new Cell(..., Date: date),
    double number => new Cell(..., Number: number),
    var other => new Cell(other?.ToString() ?? string.Empty)
};
```
`ExcelDataReader` ya hace la conversión de fecha por su cuenta: si una celda numérica tiene aplicado un formato de fecha en el propio libro de Excel, `GetValue` no devuelve el número de serie crudo, devuelve ya un `DateTime` de verdad — no hace falta `DateTime.FromOADate` a mano aquí (esa conversión sí hace falta más adelante, en la mini-fase B, para fechas que llegan como **texto**, no como celda tipada).

**Por qué no hay ningún test de `.xls` leyendo un fichero real**: a diferencia de `.xlsx` (que `ClosedXML`, una dependencia de test, puede generar de verdad — ver más abajo), no hay ninguna librería ya instalada que sepa **escribir** el formato OLE antiguo de `.xls` para fabricar un fichero de prueba. `DetectFormat` sí está probado para la firma OLE; la lectura real de un `.xls` de verdad queda sin cubrir por un test propio — se apoya en que `ExcelDataReader` ya tiene sus propios tests para ese formato, aguas arriba.

### CSV: codificación y separador, antes de poder parsear nada

```csharp
internal static Encoding DetectCsvEncoding(byte[] content, out int preambleLength)
```
"Si hay BOM, la del BOM. Si no, prueba UTF-8 estricto y, si falla, Windows-1252" (apartado 9.2). El primer bloque comprueba los BOM conocidos (UTF-8, UTF-16 LE/BE, UTF-32) comparando los primeros bytes con el *preámbulo* propio de cada `Encoding` (`GetPreamble()`). Si ninguno coincide, intenta decodificar como UTF-8 con un `UTF8Encoding` construido con `throwOnInvalidBytes: true` — a diferencia de `Encoding.UTF8` (la instancia compartida, que por defecto sustituye los bytes inválidos por `�` en silencio en vez de avisar), esta variante lanza `DecoderFallbackException` en cuanto encuentra una secuencia de bytes que no es UTF-8 válido, que es exactamente la señal que hace falta para decidir "esto no es UTF-8, prueba con Windows-1252".

`Encoding.GetEncoding(1252)` necesita que `CodePagesEncodingProvider` esté registrado — ver `AssemblyInit.cs` más abajo.

```csharp
internal static char DetectCsvDelimiter(string text)
```
"Detecta `;`, `,`, tabulador o `|` por la constancia del número de campos en las primeras 20 líneas" (apartado 9.2). Para cada candidato, cuenta cuántos campos tendría cada una de las primeras 20 líneas no vacías con ese separador, y se queda con el candidato cuyo recuento **más repetido** (la moda) aparece en más líneas — el que "divide de forma más constante". Un candidato cuya moda es `1` (es decir, ese carácter no aparece casi nunca en el texto) se descarta sin más, aunque esa "constancia" sea perfecta en términos absolutos — un separador que nunca separa nada no es un separador real, por muy constante que sea su recuento de 1.

```csharp
private static int CountFields(string line, char delimiter)
```
Un contador de campos consciente de las comillas — igual que el propio parseo final, no cuenta un delimitador si está dentro de un campo entrecomillado (`inQuotes`). Sin esto, un concepto bancario como `"PAGO, VARIOS"` haría que la coma pareciera el separador real aunque el fichero use punto y coma.

### El parseo de verdad: `CsvHelper`

```csharp
var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
{
    Delimiter = delimiter.ToString(),
    HasHeaderRecord = false,
    BadDataFound = null,
    MissingFieldFound = null,
};

using var parser = new CsvParser(textReader, configuration);
while (parser.Read()) { var record = parser.Record; /* string[] de esta fila */ }
```
`HasHeaderRecord = false` porque, a estas alturas, `SpreadsheetReader` todavía no sabe si la primera fila es una cabecera o no — esa decisión es el apartado 9.3, de la mini-fase C; aquí se leen **todas** las filas tal cual, sin descartar ninguna. `BadDataFound`/`MissingFieldFound` a `null` desactivan las excepciones por defecto de `CsvHelper` ante una fila con comillas mal cerradas o con menos campos que las demás — un extracto bancario real puede tener alguna fila rara, y el apartado 9.2 no pide rechazar el fichero entero por eso, solo saltarse esa fila más adelante (apartado 9.5, mini-fase D) si de verdad no tiene sentido.

**Por qué CsvHelper 33.1.0, no la última (34.x)**: la versión 34 reescribió su API por dentro (ya no existen `CsvConfiguration`/`CsvParser` tal cual se usan aquí) — se instaló por error al pedir la última versión disponible sin fijar un número, y el propio compilador lo dejó claro en cuanto `CsvHelper.Configuration` dejó de existir. 33.1.0 es la última versión con la API "clásica", bien documentada y estable en la que se apoya este código.

### Los límites del apartado 9.2

```csharp
public const int MaxFileSizeBytes = 10 * 1024 * 1024;
public const int MaxRows = 50_000;
```
"10 MB y 50.000 filas. Si se superan, error claro en español" — el de tamaño se comprueba **antes** de intentar leer nada (sobre los bytes crudos, con `ArgumentException`, que el pipeline ya traduce a `400` vía `ArgumentExceptionHandler`); el de filas se comprueba **después** de convertir a cuadrícula, una vez por cada hoja (un libro de Excel con varias hojas podría tener una hoja enorme y otras pequeñas — el límite se aplica hoja a hoja, no al total del libro).

---

## `AssemblyInit.cs`

```csharp
internal static class AssemblyInit
{
    [ModuleInitializer]
    internal static void RegisterCodePages() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
}
```
`Windows-1252` (el `Encoding.GetEncoding(1252)` que usa el fallback de CSV, y el que necesitan algunos `.xls` antiguos) no está disponible en .NET por defecto — hay que registrar `CodePagesEncodingProvider` primero. El sitio obvio sería una línea en `Program.cs`, pero eso **solo se ejecuta cuando la app de verdad arranca** (incluido a través de `WebApiFactory` en los tests HTTP, que sí levanta el servidor de verdad) — un test puro de `SpreadsheetReaderTests` que llama a `SpreadsheetReader.Read(...)` directamente, sin pasar por ningún servidor, nunca ejecutaría esa línea, y el primer test que probara el camino de Windows-1252 fallaría con `NotSupportedException` si por casualidad se ejecutara antes que cualquier test HTTP en el mismo proceso.

Un [*module initializer*](https://learn.microsoft.com/dotnet/csharp/language-reference/attributes/general#moduleinitializerattribute) (`[ModuleInitializer]`) resuelve esto de raíz: el runtime lo ejecuta automáticamente la primera vez que se carga el ensamblado `SubscriptionManager.API`, antes de que se use ninguna clase suya — da igual si quien lo carga es la app real (vía `Main`) o un test que nunca pasa por ahí. No depende del orden de ejecución de los tests, ni de que algún otro test "ya lo haya registrado de pasada".

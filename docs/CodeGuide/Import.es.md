# 🔬 Guía de Código — `Import/`

[← Índice](./CodeGuide.es.md)

El importador de extractos bancarios (apartado 9) — con diferencia, el subsistema más grande del proyecto, troceado en 8 mini-fases dentro de la Fase 4. Mini-fase A: convertir el fichero que sube el usuario en una cuadrícula de celdas uniforme, sin saber todavía nada de fechas, importes, cabeceras ni columnas. Mini-fase B: el núcleo de parseo de fechas e importes (apartado 9.5) — funciones puras, sin E/S, que todavía no deciden **qué columna** es cuál (eso es la mini-fase C); solo saben convertir un valor ya aislado, dado el criterio de ambigüedad (orden día/mes, separador decimal) que la mini-fase C calculará por columna.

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

---

## `DateParsing.cs` (apartado 9.5, la mitad de fechas)

```csharp
public enum DayMonthOrder { DayFirst, MonthFirst }
```
El apartado 9.5 dice que, para un texto como "02/11/2026", el orden día/mes se decide **por columna**, no fila a fila — una vez decidido, se aplica igual a todas las celdas de esa columna. `DayMonthOrder` es, literalmente, ese veredicto ya tomado; quien llama a `DateParsing` se lo pasa, no lo calcula esta clase para cada valor suelto (eso sería contradictorio con "por columna").

### `TryParseDate(Cell, DayMonthOrder)` — la cascada de tres intentos

```csharp
public static DateOnly? TryParseDate(Cell cell, DayMonthOrder order)
{
    if (cell.Date is { } date) { return DateOnly.FromDateTime(date); }
    if (cell.Number is { } number) { return TryParseExcelSerialDate(number); }
    return cell.Text.Length == 0 ? null : TryParseDateText(cell.Text, order);
}
```
Tres caminos, en el mismo orden que describe el apartado 9.5: si la celda ya es una fecha de Excel tipada (mini-fase A ya hizo esa conversión), se usa tal cual — `order` ni se consulta, porque no hay ninguna ambigüedad que resolver, la propia celda ya sabe qué es. Si es un número **sin tipar como fecha**, se prueba como número de serie de Excel (`TryParseExcelSerialDate`, ver abajo) — esto cubre el caso de una celda que en el libro es un número plano, pero que en realidad representa una fecha (una celda con formato de fecha mal aplicado, por ejemplo). Si no hay nada tipado, se parsea el texto de la celda, ahí sí con el `order` de la columna.

### `TryParseExcelSerialDate(double)` — "incluido el número de serie: `DateTime.FromOADate`"

```csharp
public static DateOnly? TryParseExcelSerialDate(double serial)
{
    try { return DateOnly.FromDateTime(DateTime.FromOADate(serial)); }
    catch (ArgumentException) { return null; }
}
```
`DateTime.FromOADate` ya lanza `ArgumentException` por su cuenta si el número está fuera del rango de fechas de automatización OLE (aproximadamente el año 100 al 9999) — así que no hace falta comprobar el rango a mano antes de llamarla, solo capturar el fallo cuando el número no representa ninguna fecha real (p. ej., un importe grande que por casualidad acaba en esta rama porque la columna, equivocadamente, se trató como columna de fecha — la decisión de "es esto una columna de fecha de verdad" es cosa de la mini-fase C, no de esta función).

### `TryParseDateText(string, DayMonthOrder)` — los seis formatos de texto

```csharp
var datePart = text.Trim().Split(' ', 2)[0]; // "con o sin hora (la hora se ignora)"

if (TryParseIso(datePart, out var isoDate)) { return isoDate; }

foreach (var separator in AmbiguousSeparators) // '/', '-', '.'
{
    var parts = datePart.Split(separator);
    // parts[2].Length == 2 solo es válido con '/' — el apartado 9.5 no lista "dd-MM-yy" ni "dd.MM.yy"
    ...
    var (day, month) = order == DayMonthOrder.DayFirst ? (first, second) : (second, first);
    if (TryCreateDate(year, month, day, out var date)) { return date; }
}
```
Primero se prueban las dos formas ISO (`yyyy-MM-dd`, `yyyy/MM/dd`) — son **las únicas de las seis sin ambigüedad posible**, porque el año va primero y tiene 4 dígitos, así que no necesitan `order` para nada. Si ninguna encaja, se prueban los tres separadores ambiguos (`/`, `-`, `.`): el apartado 9.5 solo admite el año corto (`dd/MM/yy`) con barra, nunca con guion o punto — de ahí la comprobación `parts[2].Length == 2 && separator != '/'` que descarta esa combinación. `(day, month)` se asigna según `order`: con `DayFirst`, el primer número es el día; con `MonthFirst`, es el mes — el resto del parseo (construir el `DateOnly`, validar que el mes esté entre 1 y 12, que el día exista de verdad en ese mes) es igual en los dos casos.

`TryCreateDate` atrapa `ArgumentOutOfRangeException` (un día 32, o un mes 25 porque `order` adivinó mal) y lo trata como "este separador no encajó", no como un error — el bucle simplemente prueba el siguiente separador.

### `DetermineDayMonthOrder(IEnumerable<string>)` — la decisión por columna

```csharp
foreach (var text in columnTexts)
{
    // ... extrae los dos primeros números de cada valor ambiguo (saltándose los de forma ISO) ...
    if (first > 12) { return DayMonthOrder.DayFirst; }
    if (second > 12) { return DayMonthOrder.MonthFirst; }
}
return DayMonthOrder.DayFirst;
```
Tal cual el apartado 9.5: recorre los valores de la columna y **se para en el primero que decide algo** — no hace falta mirar toda la columna si el segundo valor ya es inequívoco. `parts[0].Length > 2` descarta las formas ISO al pasar (un año de 4 dígitos nunca puede confundirse con un día o un mes). Si ningún valor de la columna decide nada (todos los días y meses son ≤ 12), el bucle termina sin devolver nada y se llega al `return DayMonthOrder.DayFirst` final — "si no se puede saber, dd/MM".

---

## `AmountParsing.cs` (apartado 9.5, la mitad de importes)

### `TryParseAmountText` — dejar que `decimal.TryParse` haga el trabajo pesado

```csharp
var cleaned = NonAmountCharacters.Replace(text, string.Empty).Trim(); // quita "€", "EUR", etc.

var format = new NumberFormatInfo { NumberDecimalSeparator = decimalSeparator.ToString(), NumberGroupSeparator = thousandsSeparator.ToString() };
const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowTrailingSign | NumberStyles.AllowParentheses
    | NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;

return decimal.TryParse(cleaned, style, format, out var value) ? value : null;
```
En vez de ir quitando el signo, los paréntesis y los separadores de miles a mano con código propio, este método configura un `NumberFormatInfo` (qué carácter es el separador decimal y cuál el de miles, según lo que ya haya decidido `DetermineDecimalSeparator` para la columna) y un `NumberStyles` que ya sabe reconocer, de serie, exactamente los casos que pide el apartado 9.5 sin necesitar ni una línea de lógica propia para cada uno:
- `AllowLeadingSign`/`AllowTrailingSign`: el signo delante ("-58,40") o detrás ("58,40-").
- `AllowParentheses`: la notación contable negativa ("(58,40)").
- `AllowThousands`: puede haber más de un separador de miles ("1.234.567,89"), sin que haga falta contarlos ni quitarlos uno a uno.

Antes de llegar a `decimal.TryParse`, `NonAmountCharacters` (una expresión regular que conserva solo dígitos, los dos posibles separadores, los signos, los paréntesis y los espacios) quita cualquier otra cosa — "€", "EUR", "$"... — porque `NumberStyles` no sabe reconocer texto de moneda arbitrario, solo símbolos de moneda configurados explícitamente (y "EUR" como prefijo de tres letras no encaja en ese mecanismo). Es la única parte que de verdad hace falta escribir a mano; todo lo demás se lo queda `decimal.TryParse`.

### `DetermineDecimalSeparator` — tres reglas, convertidas en votos

```csharp
if (lastComma >= 0 && lastDot >= 0)
{
    if (lastComma > lastDot) { commaVotes++; } else { dotVotes++; }
}
else if (lastComma >= 0 && DigitsImmediatelyAfter(text, lastComma) is 1 or 2) { commaVotes++; }
else if (lastDot >= 0 && DigitsImmediatelyAfter(text, lastDot) is 1 or 2) { dotVotes++; }
```
Las tres reglas del apartado 9.5, convertidas en un sistema de votos por valor, en vez de intentar decidir con el primer valor que se encuentre: cada valor de la columna aporta un voto a `,` o a `.` (o ninguno, si no da ninguna pista), y al final gana el separador con más votos — `commaVotes >= dotVotes ? ',' : '.'` (empate a cero, o empate real, se resuelve a favor de la coma, la convención española por defecto de la app).

La regla 3 ("un `.` seguido de exactamente 3 dígitos cuenta como separador de miles, no decimal, si ya hay otro valor con `,` decimal") no necesita código propio — simplemente, un valor así **nunca vota** por `.` como decimal (`DigitsImmediatelyAfter` da `3`, no `1` ni `2`, así que ninguna de las dos ramas de los `else if` se cumple). Si en la columna hay otro valor que sí vota por `,`, la coma gana por tener más votos que el cero que tiene el punto; si no hay ningún otro voto en toda la columna, se cae en el "sin pruebas, por defecto `,`" — que es, en la práctica, el mismo resultado que pedía la regla, solo que llegado por el camino de "no hay pruebas" en vez de por una comprobación explícita de "¿hay algún valor con `,` decimal en esta columna?".

# 🔬 Guía de Código — `Import/`

[← Índice](./CodeGuide.es.md)

El importador de extractos bancarios (apartado 9) — con diferencia, el subsistema más grande del proyecto, troceado en 8 mini-fases dentro de la Fase 4. Mini-fase A: convertir el fichero que sube el usuario en una cuadrícula de celdas uniforme, sin saber todavía nada de fechas, importes, cabeceras ni columnas. Mini-fase B: el núcleo de parseo de fechas e importes (apartado 9.5) — funciones puras, sin E/S, que todavía no deciden **qué columna** es cuál; solo saben convertir un valor ya aislado, dado el criterio de ambigüedad (orden día/mes, separador decimal) que la mini-fase C calcula por columna. Mini-fase C (apartados 9.3 y 9.4): encontrar la fila de cabecera y asignar cada columna a su papel — fecha, concepto, importe (o cargo y abono), saldo, signo — por contenido, con los sinónimos de cabecera solo como desempate, y el mecanismo de `ImportProfile` para recordar una asignación ya confirmada. Mini-fase D (resto del apartado 9.5): con una `ColumnMapping` ya decidida, convertir cada fila de datos en un `Movement` de verdad (o descartarla, contando `skippedRows`), y fundir en uno los movimientos idénticos que aparezcan repetidos entre varios ficheros de la misma sesión. Mini-fase E (apartado 9.6) — la pieza más grande de todas, dividida a su vez en 5 sub-pasos (E1 a E5): E1 normaliza el concepto bancario a solo lo que identifica el servicio, y agrupa los cargos que comparten ese concepto normalizado. E2 separa cada grupo en una o más series, cuando en realidad esconde más de un cobro real (dos líneas de móvil, luz y gas de la misma compañía...). E3 clasifica cada serie de 2 o más cargos — intervalo, regularidad, importe fijo/variable/irregular y confianza — todavía sin catálogo. E4 conecta con el catálogo: nombre/tipo/color/icono por `bankPattern` (el más largo gana) o `kindHints`, el caso luz/gas, la subida de confianza a `High` por coincidir con el catálogo, y la fusión de grupos distintos que resultan ser el mismo cobro real. E5, el último sub-paso: los dos casos especiales que dependen del catálogo (un cargo único anual, dos cargos sin intervalo) y el ensamblado final de cada propuesta de detección — con esto se cierra el apartado 9.6 entero. Mini-fase F (apartado 9.7): con menos de 13 meses de movimientos, sugiere los elementos del catálogo marcados `suggestIfMissing` que no se hayan detectado — simplemente porque un extracto corto no les ha dado tiempo a aparecer. Mini-fase G1: la primera pieza de la capa de sesión — `FileAnalysis.cs` ata lectura, cabecera/columnas (ahora con `ImportProfile` de verdad) y normalización en una sola función pura por fichero; el resto de G (sesiones en `IMemoryCache`) vive en la carpeta nueva `Imports/`, documentada aparte en [Imports.es.md](./Imports.es.md); los endpoints que las usan viven en `ImportsController`, documentados en [Controllers.es.md](./Controllers.es.md). Mini-fase G3: `FileAnalysis.Analyze` aprende a derivar el separador decimal del contenido cuando una asignación manual no lo trae puesto, para que `PUT /api/imports/{id}/files/{fileId}/mapping` (documentado en [Controllers.es.md](./Controllers.es.md)) no tenga que calcularlo por su cuenta. Mini-fase G4: `SessionDetection.cs` conecta por fin toda la mini-fase E y la F sobre los movimientos de una sesión completa — al cablearlo de verdad aparecieron dos huecos reales en E4/E5 (la fusión perdía el `CatalogItem` de las series que no se fusionaban; el caso especial del cargo único anual exigía un elemento concreto que la mayoría de los seguros del catálogo real nunca tienen), ya corregidos en sus propias secciones más arriba. Mini-fase H1 (apartado 9.8, confirmar/commit): `ChargeDedupKey.cs` calcula la clave que evita duplicar un cobro ya importado en una sesión anterior. Mini-fase H2: la misma confirmación aprende a fusionar una detección con un gasto que ya existe (por `catalogId` o por nombre+tipo) en vez de crear otro, usando esa misma clave para no duplicar los cobros que ya tuviera, y a avisar (sin tocarlo) cuando el importe de un gasto `Fixed` ha cambiado. Mini-fase H3, la última de la Fase 4 entera: la confirmación también acepta los `catalogId` de los anuales sugeridos (apartado 9.7) que el usuario haya marcado, creando un gasto incompleto por cada uno con los valores por defecto del catálogo — el mismo camino que un alta manual desde `POST /api/expenses`, documentado en [Controllers.es.md](./Controllers.es.md).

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

---

## `TextNormalization.cs`

```csharp
public static string Normalize(string text)
```
El apartado 9.4 pide la misma normalización en tres sitios distintos — los sinónimos, la puntuación de cabecera y la firma de `ImportProfile` —: "minúsculas, sin tildes, recortados" (y, para la firma, además "espacios internos simples"). En vez de repetirla tres veces, esta única función minúsculiza, quita los diacríticos descomponiendo el texto a su forma `FormD` (cada letra con tilde se parte en la letra base más una marca de acento separada, `UnicodeCategory.NonSpacingMark`) y filtrando esas marcas, recompone a `FormC`, y colapsa cualquier espacio interno a uno solo. `ColumnSynonyms`, `HeaderSignature` y `HeaderDetection` llaman todos a esta misma función — así "Fecha Operación", "FECHA OPERACION" y "  fecha   operación  " son, a todos los efectos de esta mini-fase, el mismo texto.

---

## `ColumnSynonyms.cs`

```csharp
public enum ImportField { Date, Concept, Amount, Debit, Credit, Balance, Sign }
```
Las listas de sinónimos del apartado 9.4, ya normalizadas, una por campo. **Solo sirven para desempatar** entre columnas que el contenido ya considera igual de válidas — nunca para decidir una columna por sí solas; `ColumnDetection` las consulta solo cuando ya tiene dos o más candidatas por contenido y necesita elegir una.

```csharp
public static bool IsKnownSynonym(string text)
public static bool Matches(ImportField field, string text)
public static bool MatchesOperationDateHint(string text)
```
`IsKnownSynonym` (¿coincide con el sinónimo de *algún* campo?) es la señal que usa `HeaderDetection` para puntuar una fila candidata a cabecera, sin que le importe todavía a qué campo concreto pertenece cada celda. `Matches` sí pregunta por un campo concreto — lo usa `ColumnDetection` para el desempate de cargo/abono. `MatchesOperationDateHint` es el caso especial del apartado 9.4: "si hay dos columnas de fecha, se prefiere la que coincide con un sinónimo de 'operación'" — comprueba solo si el texto normalizado *contiene* "operacio" (de "operación"/"operacio"), no si es igual a un sinónimo completo, porque la pista debe reconocer tanto "Fecha Operación" como "F. Operación" como "Data Operacio".

---

## `ContentHeuristics.cs`

```csharp
internal static bool LooksLikeDate(Cell cell)
internal static bool LooksLikeNumber(Cell cell)
internal static bool LooksLikeText(Cell cell)
```
Una celda de CSV nunca viene tipada (`Cell.cs`: "una celda de CSV no lleva `Number`/`Date`, todo es texto plano") — así que "¿esta celda es una fecha/un número/una etiqueta de texto?" no se puede responder mirando si `Number`/`Date` están rellenos, hay que intentar parsearla de verdad. `LooksLikeDate`/`LooksLikeNumber` prueban **las dos** variantes de ambigüedad (`DayFirst`/`MonthFirst`, separador `,`/`.`) porque, en este punto, todavía no se sabe cuál es la real para esa columna — eso es justo lo que decide `ColumnDetection` más adelante; aquí solo hace falta una respuesta aproximada de "esto podría ser una fecha/un número", no el valor exacto. `LooksLikeText` es "ni lo uno ni lo otro, y no está vacía" — la usan tanto `HeaderDetection` (mayoría de texto en una fila candidata) como `ColumnDetection` (columna de concepto). Es `internal`, no `public`: es un detalle de implementación compartido entre esos dos ficheros, no una API propia del importador.

---

## `HeaderSignature.cs`

```csharp
public static string Compute(IReadOnlyList<Cell> headerRow)
{
    var joined = string.Join('|', headerRow.Select(cell => TextNormalization.Normalize(cell.Text)));
    var hash = SHA256.HashData(Encoding.UTF8.GetBytes(joined));
    return Convert.ToHexStringLower(hash);
}
```
"Perfiles recordados" del apartado 9.4: normaliza cada celda de la cabecera, las une con `|`, y aplica SHA-256. El resultado (64 caracteres hexadecimales) es exactamente lo que `ImportProfile.HeaderSignature` valida con su propia expresión regular (`^[0-9a-f]{64}$`, ver `Domain/Entities/ImportProfile.cs`) — el texto normalizado en sí **nunca se guarda**, solo su hash, así que dos cabeceras distintas que por pura casualidad colisionaran en el hash serían indistinguibles para el importador (en la práctica, irrelevante con SHA-256).

---

## `HeaderDetection.cs` (apartado 9.3)

```csharp
public sealed record HeaderDetectionResult(int? HeaderRowIndex, int DataStartRow);

public static HeaderDetectionResult Detect(IReadOnlyList<IReadOnlyList<Cell>> rows)
```
Recorre como mucho las primeras 30 filas, puntúa cada una como posible cabecera, y se queda con la de mayor puntuación — o, si ninguna puntúa nada, informa "sin cabecera" (`HeaderRowIndex: null`, `DataStartRow: 0`) para que el resto del importador trabaje desde la fila 0 con detección por contenido, tal cual pide el apartado 9.3.

### La puntuación — por qué la mayoría de texto **no** es solo un sumando más

```csharp
var textCellCount = nonEmptyCells.Count(ContentHeuristics.LooksLikeText);
if (textCellCount * 2 <= nonEmptyCells.Count) { return 0; } // la fila ni entra en la carrera

var score = 10;
score += nonEmptyCells.Count(cell => ColumnSynonyms.IsKnownSynonym(cell.Text)) * 5;
if (HasStableColumnsBelow(rows, rowIndex)) { score += 10; }
```
El apartado 9.3 describe tres señales ("la mayoría de celdas son texto, coincide con sinónimos..., y las filas de debajo tienen fechas y números en columnas estables"), pero combinarlas como tres sumandos independientes tiene un fallo: **cualquier fila de datos también tiene columnas estables debajo de ella** (toda la tabla es estable, por definición, si de verdad es un extracto bancario bien formado) — así que una fila de datos cualquiera acabaría puntuando solo por la señal de estabilidad, sin necesitar parecer una cabecera en absoluto. Por eso la mayoría-de-texto es una **puerta** (si no se cumple, la fila puntúa 0 y queda descartada de raíz), no un sumando más junto a los otros dos.

### `HasStableColumnsBelow` — la ventana de 10 filas, y el umbral del 90 %

```csharp
var belowRows = rows.Skip(headerRowIndex + 1).Take(StabilityWindow).ToList(); // StabilityWindow = 10
```
El apartado 9.3 no dice cuántas filas mirar "debajo" de la candidata — mirar las 50.000 filas que como mucho puede tener el fichero (apartado 9.2) sería ir muy lejos para una señal que solo necesita confirmar un patrón, así que esta implementación se queda con una ventana de 10, suficiente para distinguir con confianza una columna de fechas o de importes real de una fila de cabecera que por casualidad tuviera algún número suelto. El umbral (90 %, `StabilityThreshold`) es el mismo que usará después `ColumnDetection` para la detección real de columnas — reutilizarlo aquí, en una señal que solo sirve para puntuar una fila candidata, mantiene coherente qué cuenta como "columna estable" en todo el importador.

---

## `ColumnMapping.cs`

```csharp
public enum ImportConfidence { High, Low }

public sealed record ColumnMapping(
    int? DateColumn, int? ConceptColumn, int? AmountColumn, int? DebitColumn, int? CreditColumn, int? SignColumn,
    string? DateFormat, char? DecimalSeparator, ImportConfidence Confidence)
{
    public bool NeedsConfirmation => Confidence == ImportConfidence.Low;
}
```
El resultado de `ColumnDetection` (y, más adelante, de aplicar un `ImportProfile` guardado). `AmountColumn` y el par `DebitColumn`/`CreditColumn` son mutuamente excluyentes — igual que exige el constructor de `ImportProfile` — porque un extracto tiene o una columna de importe con signo, o dos columnas separadas de cargo y abono, nunca las dos cosas a la vez. `NeedsConfirmation` no es un dato más que haya que llevar aparte: es, literalmente, `Confidence == Low` — el apartado 9.4 dice que la confianza baja *implica* `needsConfirmation: true`, así que expresarlo como una propiedad calculada evita que las dos pudieran, por error, quedar en desacuerdo.

---

## `ColumnDetection.cs` (apartado 9.4) — la pieza más grande de la mini-fase C

```csharp
public static ColumnMapping Detect(IReadOnlyList<IReadOnlyList<Cell>> dataRows, IReadOnlyList<Cell>? headerRow = null)
```
El orden de detección importa, porque cada papel se descarta de la lista de candidatos de los siguientes: primero la fecha, después el saldo (frente al importe), después el importe (o, si no hay uno solo, cargo y abono), después el signo, y por último el concepto — con las columnas ya usadas por los pasos anteriores.

### Por qué la columna de fecha se excluye explícitamente antes de buscar columnas numéricas

```csharp
var numericCandidateColumns = columns.Where(column => column.Index != dateColumn).ToList();
```
`AmountParsing.TryParseAmountText` quita cualquier carácter que no sea un dígito, un separador, un signo o un paréntesis — pensado para despojar símbolos de moneda ("€", "EUR"). Pero una fecha como "01/02/2026" también tiene esa forma vista "al revés": al quitarle las barras queda "01022026", que `decimal.TryParse` acepta sin problema como un número entero válido. Sin excluir la columna de fecha de raíz, esta "número" fantasma podía colarse como candidata a importe o a saldo. Como la fecha ya se ha decidido en el primer paso, excluirla del resto de la detección numérica es más seguro que confiar en que esos números fantasma nunca cuadren por casualidad con las pruebas de importe o de saldo.

### Fecha — 90 % de celdas no vacías, desempate por "operación", y por qué más de un candidato siempre es `Low`

```csharp
if (candidates.Count > 1 && headerRow is not null)
{
    var withHint = candidates.Where(c => ColumnSynonyms.MatchesOperationDateHint(headerRow[c.Index].Text)).ToList();
    if (withHint.Count > 0) { chosen = withHint[0]; }
}
return (chosen.Index, candidates.Count > 1, format); // ambigua si hubo más de un candidato, incluso con pista
```
El apartado 9.4 dice que la confianza es `Low` "si se ha elegido entre candidatos parecidos" — y eso incluye el caso en que la pista de "operación" sí resolvió el empate: **hizo falta elegir**, así que cuenta como ambiguo igualmente, aunque la elección en sí fuera correcta sin lugar a dudas.

### Saldo frente a importe — la relación `saldo[i] ≈ saldo[i−1] + importe[i]`, en los dos sentidos

```csharp
var rowIndexes = Enumerable.Range(0, balanceColumn.Cells.Count).ToList();
if (reversed) { rowIndexes.Reverse(); }
...
if (Math.Abs(previousBalance.Value + amount.Value - balance.Value) <= BalanceTolerance) { matches++; }
```
Un extracto puede venir con las filas más antiguas primero o las más recientes primero — el apartado 9.4 pide probar "los dos sentidos de orden de las filas" precisamente por eso. `reversed` no cambia el contenido de las celdas, solo el **orden en que se visitan** al acumular `previousBalance`; si el fichero viene del más reciente al más antiguo, solo el sentido invertido encontrará la relación. La columna que cumple la relación (con el 90 % de las comparaciones posibles, el mismo umbral que el resto del apartado) se marca como saldo y queda excluida de las candidatas a importe; la "otra" columna de la relación cuenta como importe **aunque, por sí sola, no tuviera decimales ni signos mezclados** — la propia relación ya demuestra que es la columna correcta.

### Importe — por qué "mezclando signos" no es una condición obligatoria

```csharp
// "con decimales y mezclando signos" describe el extracto típico, donde el signo va en el
// propio número — pero el apartado 9.4 también cubre el caso sin signos negativos, con una
// columna D/H aparte (DetectSignColumn), así que los signos mezclados no pueden ser obligatorios.
if (numericRatioOk && (isBalanceProven || hasDecimals)) { candidates.Add(column.Index); }
```
Una lectura literal de "con decimales y mezclando signos" como condición obligatoria rompería el propio caso que el apartado 9.4 describe justo a continuación: una columna de importe sin ningún valor negativo, con el signo en una columna aparte (`D`/`H`, `Debe`/`Haber`...). Si se exigieran signos mezclados siempre, esa columna nunca podría calificar como importe, y la columna de signo nunca llegaría a comprobarse. Por eso solo hacen falta el 90 % numérico y la presencia de decimales (para descartar una columna de referencias o de números de tarjeta, que son enteros).

```csharp
var numericRatioOk = values.Count >= Math.Ceiling(nonBlankRowCount * ContentThreshold); // sobre las filas no en blanco, no solo las celdas no vacías de la columna
```
Esta cuenta es a propósito sobre las filas, no sobre las celdas no vacías de la propia columna: una columna de cargo (o de abono) solo está rellena en, más o menos, la mitad de las filas — si el 90 % se midiera solo sobre sus propias celdas no vacías, daría casi siempre el 100 % y la columna de cargo se colaría como si fuera, ella sola, una columna de importe completa, antes de que `DetectDebitCreditColumns` llegara siquiera a probarse. Medirlo sobre las filas exige que una columna de importe de verdad tenga un valor en (casi) todos los movimientos, que es justo lo que la distingue de la mitad de un par cargo/abono.

**Corrección de la mini-fase G1: el denominador son las filas que no están totalmente en blanco, no todas las filas sin más.** La primera versión de esta regla (mini-fase D) medía el ratio sobre `dataRows.Count` literal — y una fila completamente vacía (un separador real entre secciones de un extracto, por ejemplo) hace bajar ese ratio sin que tenga nada que ver con un cargo/abono a medio rellenar. `Detect` calcula ahora `nonBlankRowCount` una sola vez (filas con al menos una celda no vacía en cualquier columna) y se lo pasa a `DetectAmountColumn` en vez de dejar que cada columna cuente sus propias filas totales — así una fila en blanco no cuenta en contra de ninguna columna, mientras que una columna de cargo/abono de verdad sigue fallando el 90 % exactamente igual que antes.

### Cargo y abono — "exactamente una llena", y quién es cargo y quién es abono

```csharp
return eitherFilledRows > 0 && exactlyOneFilledRows >= Math.Ceiling(eitherFilledRows * ContentThreshold);
```
"En al menos el 90 % de las filas, hay exactamente una llena" (apartado 9.4) — se mide sobre las filas donde *alguna* de las dos columnas tiene algo, no sobre el total de filas del fichero (una fila totalmente vacía, de separación entre meses por ejemplo, no debería contar en contra). Sin pista de cabecera, la izquierda se trata como cargo por defecto; con pista, si el sinónimo de "abono" aparece en la cabecera de la columna de la izquierda y el de "cargo" en la de la derecha, se intercambian — el apartado 9.4 no fija qué columna va primero en el fichero, así que el orden real en el banco decide, no una convención de este código.

### Columna de signo — exige que la columna entera sea, sin excepción, uno de los pares de token

```csharp
if (SignTokenPairs.Any(pair => normalizedValues.SetEquals(new[] { pair.A, pair.B }))) { return column.Index; }
```
`SetEquals` compara el conjunto de valores **distintos** de la columna con el par exacto (`d`/`h`, `debe`/`haber`, `cargo`/`abono`, `-`/`+`) — no basta con que la mayoría de los valores sean esos dos, tienen que ser **únicamente** esos dos, sin un tercer valor suelto. El apartado 9.4 solo activa esta búsqueda "si el importe no tiene negativos" — si ya hay algún negativo en la columna de importe, el signo ya está donde tiene que estar y no hace falta (ni tiene sentido) buscar una columna de signo aparte.

### Concepto — más valores distintos, y luego más longitud media

```csharp
var best = candidates.OrderByDescending(c => c.DistinctCount).ThenByDescending(c => c.AverageLength).First();
```
El apartado 9.4 pide "la columna de texto con más valores distintos y mayor longitud media" — como criterio único, no como dos pruebas independientes, aquí se interpreta como "ordena primero por valores distintos, y usa la longitud media solo para desempatar", porque en la práctica una columna de categorías cortas y repetidas (p. ej. "Gastos"/"Ingresos") nunca debería ganarle a la columna de concepto real solo por tener frases algo más largas de media.

### La confianza — exactamente la regla del apartado 9.4, sin añadir ni quitar casos

```csharp
var unambiguousCore =
    dateColumn is not null && !dateAmbiguous
    && conceptColumn is not null && !conceptAmbiguous
    && ((hasAmount && !amountAmbiguous) || (hasDebitAndCredit && !debitCreditAmbiguous));
var confidence = unambiguousCore ? ImportConfidence.High : ImportConfidence.Low;
```
"`High`: fecha, concepto e importe (o cargo y abono) asignados sin ambigüedad y validados por contenido. `Low`: en cualquier otro caso." — cada mini-detección anterior ya devuelve su propio "¿hizo falta elegir entre candidatos parecidos?" (`dateAmbiguous`, `amountAmbiguous`...); esta última línea solo los combina, sin repetir ninguna de las comprobaciones de contenido que ya hizo cada detector.

---

## `SavedImportProfiles.cs` — el puente, puro, hacia `ImportProfile`

```csharp
public static ImportProfile? TryFind(string headerSignature, IEnumerable<ImportProfile> profiles)
public static ColumnMapping ToColumnMapping(ImportProfile profile)
```
"Perfiles recordados" del apartado 9.4, pero **sin** tocar `DbContext` ni ningún repositorio — igual que el resto de `Import/`, esta clase recibe los perfiles candidatos como simples datos y decide con ellos, pura y testeable sin base de datos de por medio. La lectura real (buscar en la tabla `ImportProfiles` por la firma calculada) y la llamada a `profile.MarkUsed()` se conectan más adelante, en la mini-fase G, cuando exista la sesión de importación y los endpoints — aquí solo se resuelve la lógica de "dado este conjunto de perfiles y esta firma, ¿cuál aplica, y cómo se traduce a un `ColumnMapping`?". `ToColumnMapping` siempre marca `ImportConfidence.High`: el apartado 9.4 es explícito en que un perfil guardado se aplica directamente, sin volver a validar por contenido.

---

## `SignTokens.cs` — extraída de la mini-fase C para que `MovementNormalization` la reutilice

```csharp
public static bool IsKnownPair(IReadOnlySet<string> normalizedDistinctValues)
public static int? SignOf(string text)
```
Los cuatro pares de token del apartado 9.4 ("D/H, Debe/Haber, Cargo/Abono o -/+") solo vivían dentro de `ColumnDetection.DetectSignColumn`, que necesita saber si una columna **es** la columna de signo. La mini-fase D necesita, además, saber qué **significa** cada valor concreto de esa columna ya elegida ("D" → negativo, "H" → positivo) — así que esos cuatro pares se sacaron a este fichero propio, con las dos preguntas por separado (`IsKnownPair` para la primera, `SignOf` para la segunda), y `ColumnDetection` pasó a llamar a `IsKnownPair` en vez de mantener su propia copia de la lista.

---

## `Movement.cs`

```csharp
public sealed record Movement(DateOnly Date, string Concept, decimal Amount);
```
La estructura interna del apartado 9.1, tal cual: "el importe es negativo para cargos y positivo para abonos". Es el tipo de salida de toda la mini-fase D — y, más adelante, la entrada de la detección de cobros recurrentes (apartado 9.6, mini-fase E).

---

## `MovementNormalization.cs` (resto del apartado 9.5)

```csharp
public sealed record NormalizationResult(IReadOnlyList<Movement> Movements, int SkippedRows);

public static NormalizationResult Normalize(IReadOnlyList<IReadOnlyList<Cell>> dataRows, ColumnMapping mapping)
```
Recibe las filas de datos ya recortadas de la cabecera (`HeaderDetection.DataStartRow` en adelante) y la `ColumnMapping` que decidió la mini-fase C, y produce la lista final de `Movement` más el recuento de filas descartadas — sin volver a tocar ninguna lógica de detección de columnas, esa ya está hecha.

### Por qué el orden día/mes no viaja dentro de `ColumnMapping`

```csharp
var dayMonthOrder = mapping.DateColumn is { } dateColumn
    ? DateParsing.DetermineDayMonthOrder(TextCellsAt(dataRows, dateColumn))
    : DayMonthOrder.DayFirst;
```
`ColumnMapping` guarda `DateFormat` (una de las seis cadenas que valida `ImportProfile`), no un `DayMonthOrder` — porque `ImportProfile` tampoco tiene ningún campo para eso: un perfil guardado siempre se reaplica asumiendo día-primero, la convención española por defecto, sin volver a mirar el contenido. Aquí, en cambio, sí hay cuadrícula de verdad delante, así que esta función recalcula el orden real de la columna de fecha con la misma función que ya usó `ColumnDetection` — barato, y evita que `ColumnMapping` tuviera que cargar con un dato que `ImportProfile` nunca podría guardar de todas formas.

### `DetermineAmount` — las tres formas de importe del apartado 9.4, en una sola función

```csharp
if (mapping.AmountColumn is { } amountIndex)
{
    var amount = AmountParsing.TryParseAmount(CellAt(row, amountIndex), decimalSeparator);
    if (amount is null) { return null; }
    if (mapping.SignColumn is { } signIndex && SignTokens.SignOf(CellAt(row, signIndex).Text) is { } sign)
    {
        return Math.Abs(amount.Value) * sign;
    }
    return amount;
}

if (mapping.DebitColumn is { } debitIndex && mapping.CreditColumn is { } creditIndex)
{
    var debit = AmountParsing.TryParseAmount(CellAt(row, debitIndex), decimalSeparator);
    var credit = AmountParsing.TryParseAmount(CellAt(row, creditIndex), decimalSeparator);
    return debit is null && credit is null ? null : (credit ?? 0m) - (debit ?? 0m);
}
```
Tres casos, uno por cada forma que puede tener el importe según la mini-fase C: una columna de importe sola (con su columna de signo opcional aplicada encima, tomando el valor absoluto antes de multiplicar — el apartado 9.4 ya garantiza que esta columna no tenía negativos propios cuando hay columna de signo, así que el signo real viene siempre de ahí); o cargo y abono, donde "importe = abono − cargo" (apartado 9.4) y una celda vacía en cualquiera de las dos cuenta como `0`, no como fallo — **excepto** si las dos están vacías a la vez, que es precisamente "sin importe" (apartado 9.5) y hace que se descarte la fila.

### Las filas que se saltan — contadas, no descartadas en silencio

```csharp
if (row.All(cell => cell.IsEmpty)) { skippedRows++; continue; }               // vacía
... date is null ...                                                          // sin fecha válida
... amount is null ...                                                        // sin importe
if (TotalsConceptPrefixes.Any(normalizedConcept.StartsWith)) { skippedRows++; continue; } // totales/saldo
```
Las cuatro razones del apartado 9.5, en el mismo orden en que las lista la especificación. Para "las de totales o saldo", el ejemplo que da la propia especificación ("filas cuyo concepto empieza por 'saldo', 'total' o 'saldo anterior'") se cubre con solo dos prefijos (`"saldo"`, `"total"`) — "saldo anterior" ya empieza por "saldo", así que listarlo aparte sería redundante.

### `Deduplicate` — se aplica entre ficheros, no dentro de uno

```csharp
public static IReadOnlyList<Movement> Deduplicate(IEnumerable<Movement> movements)
```
Esta función no la llama `Normalize` por su cuenta: cada fichero se normaliza por separado primero, y es quien orquesta la sesión completa (mini-fase G) quien junta los movimientos de todos los ficheros subidos y llama aquí una sola vez, al final — tal cual pide el apartado 9.5, que habla de "dos ficheros de la misma sesión" que se solapan, no de duplicados dentro de un único fichero. La clave de igualdad es `(fecha, importe, concepto normalizado)`, con el mismo `TextNormalization.Normalize` que usa el resto del importador — así "SUPERMERCADO" y "  supermercado  " cuentan como el mismo concepto a efectos de deduplicación, sin que haga falta la normalización mucho más agresiva del apartado 9.6 (que vendrá en la mini-fase E, y es para agrupar, no para esto).

---

## Mini-fase E — detección de cobros recurrentes (apartado 9.6), en 5 sub-pasos

La pieza más grande del importador, trabajando siempre sobre los movimientos de **todos** los ficheros de la sesión ya normalizados (mini-fase D) y deduplicados. E1 (abajo) es el primer sub-paso; E2 a E5 vendrán después, cada uno sobre el anterior.

### `TextNormalization.cs` — `StripAccents` y `CollapseWhitespace`, ahora públicos por separado

```csharp
public static string StripAccents(string text) // sin cambiar mayúsculas/minúsculas
public static string CollapseWhitespace(string text)
```
Hasta la mini-fase D, `Normalize` (minúsculas) era la única normalización del importador. El apartado 9.6 pide algo parecido pero en **mayúsculas** ("mayúsculas y sin tildes") — así que, en vez de duplicar el código de quitar tildes dentro de `ConceptGrouping`, se extrajeron las dos mitades independientes de `Normalize` (quitar tildes; colapsar espacios) a métodos propios y reutilizables. `Normalize` en sí no cambia de comportamiento, solo pasó a estar escrita en términos de los otros dos.

### `ConceptGrouping.cs` (apartado 9.6, paso 1 y la primera mitad del paso 2) — E1

```csharp
public sealed record ConceptGroup(string NormalizedConcept, IReadOnlyList<Movement> Charges);

public static string Normalize(string concept)
public static IReadOnlyList<ConceptGroup> Group(IEnumerable<Movement> movements)
```

**El orden de las cuatro limpiezas del paso 1 importa.** El apartado 9.6 las lista como viñetas independientes ("quitar secuencias de 4+ dígitos...", "quitar máscaras tipo XXXX1234", "quitar prefijos habituales"), pero aplicarlas en el orden equivocado deja basura suelta:

```csharp
var upper = TextNormalization.StripAccents(concept).ToUpperInvariant();
var withoutDates = ShortDate.Replace(upper, string.Empty);          // "01/02" antes de...
var withoutReferences = CardMaskOrLongDigits.Replace(withoutDates, string.Empty); // ...quitar dígitos sueltos
```
Si una fecha completa como "01/02/2026" se encontrara primero con la regla de "4 o más dígitos", solo se comería el año ("2026"), dejando "01/02/" con una barra colgando. Al revés — la fecha corta `dd/mm` primero, los dígitos de 4 o más después — "01/02" se quita entero como fecha, y lo que le sigue ("/2026") pierde su "2026" con la otra regla, dejando solo una barra suelta que sí se limpia después:

```csharp
private static readonly Regex DanglingPunctuation = new(@"(^|(?<=\s))[/\-.]+((?=\s)|$)", RegexOptions.Compiled);
```
Esta expresión regular es la red de seguridad para esa barra (o guion, o punto) que las dos limpiezas anteriores pueden dejar aislada — pero solo cuando está sola, al principio/final del texto o rodeada de espacios; un punto como el de "NETFLIX.COM" no toca ningún espacio ni ningún borde, así que no se ve afectado.

**Las máscaras y los dígitos largos comparten una sola expresión regular**, no dos:
```csharp
private static readonly Regex CardMaskOrLongDigits = new(@"X{4,}\d*|\d{4,}", RegexOptions.Compiled);
```
Un número de tarjeta enmascarado como "4532XXXXXXXX1234" tiene, en realidad, dos partes que cada regla por separado ya sabría reconocer: "4532" son 4 dígitos sueltos, y "XXXXXXXX1234" es la máscara propiamente dicha (cuatro o más `X` seguidas, opcionalmente, de más dígitos). Una sola expresión con alternancia (`|`) encuentra las dos partes en una sola pasada, en vez de encadenar dos `Regex.Replace` distintos para lo que, en la práctica, siempre aparece junto.

**Los prefijos se prueban del más largo al más corto**, calculado una vez (`PrefixesByDescendingLength`), no escritos a mano en ese orden — así "ADEUDO SEPA" nunca puede perder la carrera contra su propio prefijo "ADEUDO": si se probara primero el corto, se quitaría solo "ADEUDO" y "SEPA" se quedaría colgando como una palabra suelta en medio del concepto.

**`Group`** filtra primero los cargos (`Amount < 0`, tal cual pide el apartado 9.6) y agrupa por el concepto ya normalizado — pero el importe de cada `Movement` dentro del grupo se queda **tal cual**, en negativo; "tomados en valor absoluto" describe cómo se van a usar sus magnitudes en los sub-pasos siguientes (mediana de días, comparación de importes...), no que el dato en sí cambie de signo aquí. Así `Movement` conserva en todo el importador el mismo significado que le dio la mini-fase D ("negativo para cargos"), sin un segundo tipo "cargo en positivo" redundante.

### `SeriesSplitting.cs` (apartado 9.6, segunda mitad del paso 2) — E2

```csharp
public sealed record ChargeSeries(IReadOnlyList<Movement> Charges);

public static IReadOnlyList<ChargeSeries> Split(ConceptGroup group)
```

Un `ConceptGroup` puede esconder más de un cobro real: la luz y el gas de la misma compañía con el mismo concepto bancario, dos líneas de móvil, varias suscripciones de Apple agrupadas bajo "APPLE.COM/BILL". `Split` decide si hace falta repartir sus cargos en varias series y, si hace falta, los reparte por día del mes (±3 días) y por importe.

**Por qué la señal para decidir si hace falta separar no puede ser "la mediana de días entre cargos consecutivos" de todo el grupo mezclado.** Es la primera idea razonable, y no funciona: dos líneas de móvil mensuales, una el día 5 y otra el día 20, producen un hueco de ~15 días cada vez que se alternan — exactamente el mismo orden de magnitud que un cargo semanal de verdad (~7 días) o quincenal (~14 días). Mirar solo la mediana de huecos no distingue "un servicio semanal" de "dos servicios mensuales intercalados": las dos cosas "parecen" frecuentes por igual.

```csharp
var chargesPerMonth = charges.GroupBy(charge => (charge.Date.Year, charge.Date.Month)).Select(month => month.Count()).ToList();
if (Median(chargesPerMonth...) >= FrequentChargesPerMonthThreshold) { return false; }
return chargesPerMonth.Any(count => count > 1);
```
La señal que sí distingue los dos casos es **cuántos cargos caen en un mes natural típico**, no cuántos días hay entre ellos: dos servicios mensuales intercalados dejan 2 cargos por mes (uno de cada), mientras que uno semanal de verdad deja 4 o 5. Por debajo de `FrequentChargesPerMonthThreshold` (4), se considera que el ritmo es "mensual o más lento" — el único régimen en el que separar por día del mes tiene sentido, y el único que cubren los ejemplos del apartado 9.6 — y entonces sí hace falta separar en series si además algún mes natural tiene más de un cargo. **Limitación aceptada y documentada:** un servicio quincenal real y único (~2 cargos/mes) no se distingue, con esta señal, de dos servicios mensuales intercalados (también ~2/mes); el código lo señala explícitamente en vez de fingir que está resuelto.

**El reparto en sí es voraz** (`greedy`, un cargo cada vez, en orden de fecha), no un *clustering* global:
```csharp
var dayMatches = series.Where(candidate => IsDayOfMonthMatch(candidate, charge)).ToList();
var eligible = dayMatches.Where(candidate => PassesAmountGate(candidate, charge)).ToList();
if (eligible.Count == 0) { series.Add([charge]); continue; }
eligible.OrderBy(candidate => Math.Abs(Mean(candidate) - Math.Abs(charge.Amount))).First().Add(charge);
```
Cada cargo nuevo busca, entre las series que ya existen, las que coinciden en día del mes (comparando contra el día medio de cada serie, que se recalcula solo con `series.Average`, sin necesitar guardarlo aparte); si ninguna coincide, abre una serie nueva. Si varias coinciden en día, el importe desempata — y aquí está el matiz del apartado 9.4: **"fijo" no es una propiedad que una serie tenga o no desde el principio**, es algo que se demuestra con al menos 2 cargos consistentes. Con 0 o 1 cargo todavía no hay pruebas de nada, así que la puerta del ±1 % (`PassesAmountGate`) se deja pasar sin más; en cuanto una serie tiene 2+ cargos **todos** dentro del ±1 % entre sí, se trata como "fija de momento" y un cargo nuevo que se salga de ese margen queda descartado de esa serie (aunque el día coincidiera) — así "varias suscripciones de Apple" con importes que cambian cada vez nunca se fragmentan en series nuevas solo porque el importe varía, pero dos líneas de móvil con importes estables y el mismo día de siempre tampoco se confunden entre sí ni con una tercera serie de importe distinto.

### `SeriesClassification.cs` (apartado 9.6, paso 3) — E3, todavía sin catálogo

```csharp
public sealed record IntervalAssignment(int Count, IntervalUnit Unit);
public enum AmountClassification { Fixed, Variable, Irregular }
public enum RecurrenceConfidence { High, Medium, NotLikelyFixed }
public sealed record SeriesClassification(IntervalAssignment? Interval, bool IsRegular, AmountClassification Amount, RecurrenceConfidence Confidence);

public static SeriesClassification Classify(ChargeSeries series)
```

Clasifica una serie de 2 o más cargos por su contenido — intervalo, regularidad e importe — y calcula la confianza **solo con esos datos**. El apartado 9.6 añade dos subidas de confianza adicionales que dependen del catálogo ("también coincidencia con catálogo, 2+ cargos y regular" para `High`; "coincidencia con catálogo con 1 solo cargo" para `Medium`) — `SeriesClassifier` no tiene ningún `CatalogService` a mano todavía, así que esas dos reglas se aplican **encima** de este resultado en la mini-fase E4, no aquí. `RecurrenceConfidence` no tiene ningún valor `Low`: el modelo del apartado 9.6 es `High`/`Medium`/el cajón "probablemente no son gastos fijos" (`NotLikelyFixed`), no una escala continua.

**`AmountClassification` no es el `AmountMode` del dominio.** `Domain.Enum.AmountMode` solo tiene `Fixed`/`Variable`/`Approximate` — no existe ningún valor para "esto no se parece a nada fijo ni variable", porque esa situación nunca llega a convertirse en un `RecurringExpense` de verdad. Pero *dentro* de la clasificación sí hace falta poder representarla (es, literalmente, la tercera posibilidad del apartado 9.6: "si no, irregular"), así que `AmountClassification` vive en `Import/` como su propio tipo, no reutilizando el del dominio.

**La tolerancia de regularidad depende de la unidad del intervalo, no de un porcentaje universal:**
```csharp
private static bool IsRegular(IReadOnlyList<int> gaps, double median, IntervalAssignment? interval) =>
    interval is { Unit: IntervalUnit.Month }
        ? gaps.All(gap => Math.Abs(gap - median) <= 5)
        : gaps.All(gap => Math.Abs(gap - median) <= median * 0.20);
```
"Todos los intervalos están a ±20 % de `m`. En los mensuales, a ±5 días" (apartado 9.6) — el ±20 % es la regla general (semanas, años, o cuando no hay intervalo asignado), pero para **cualquier** intervalo cuya unidad sea "mes" (1, 2, 3 o 6 meses) se usa en su lugar un margen fijo de 5 días, más estricto que el 20 % en la mayoría de los casos (20 % de 30 días son 6 días; de 90 días, 18) — tiene sentido: una factura mensual que varía de fecha por fines de semana o festivos se mueve un par de días, no un 20 % del mes entero.

**La confianza `Medium` por "irregularidad leve" usa un ±35 % llano, sin la excepción de los ±5 días de los mensuales:**
```csharp
private static bool HasOnlyMildIrregularity(IReadOnlyList<int> gaps, double median) =>
    gaps.All(gap => Math.Abs(gap - median) <= median * 0.35);
```
El apartado 9.6 solo repite el porcentaje (35 %) para este caso, sin mencionar ningún margen fijo en días — así que, a diferencia de `IsRegular`, aquí no hay ninguna rama especial para "mensuales"; se interpreta como una regla deliberadamente más simple y más laxa, pensada solo como red de seguridad para que una serie casi regular no caiga directamente en el cajón de "probablemente no son gastos fijos".

**Dos cargos nunca llegan a confianza `High` por contenido**, aunque sean perfectamente regulares: la regla de `High` del apartado 9.6 exige "3 o más cargos" explícitamente; con solo 2, lo máximo posible sin catálogo es `Medium` (la subida a `High` con 2 cargos solo existe, en el apartado 9.6, a través de la coincidencia con catálogo — "también coincidencia con catálogo, 2 o más cargos y regular" — que todavía no se evalúa aquí).

### `CatalogMatching.cs` (apartado 9.6, mitad del catálogo) — E4

```csharp
public sealed record CatalogMatch(CatalogItem? Item, CatalogKindHint? KindHint, string Pattern);

public static CatalogMatch? Match(string normalizedConcept, CatalogDocument catalog)
public static CatalogItem? DisambiguateLuzOrGas(CatalogMatch match, string normalizedConcept, CatalogDocument catalog)
public static RecurrenceConfidence ApplyCatalogConfidenceBump(RecurrenceConfidence baseConfidence, int chargeCount, bool isRegular, CatalogMatch? match)
```

**Los elementos del catálogo ganan siempre a los `kindHints`**, nunca se comparan por longitud entre sí: "si no coincide con ningún elemento, se prueban los `kindHints`" (apartado 9.4) significa que `kindHints` es, literalmente, el plan B — se intenta buscar primero entre los `Items`, y solo si ninguno coincide se mira la lista de `KindHints`. Esto coincide con la nota del apartado 10.2: "si un patrón aparece en un elemento y en `kindHints`, gana el elemento" — ni siquiera importa cuál de los dos patrones sea más largo.

**"Gana el patrón más largo" sí se compara dentro de cada una de las dos listas**, probando cada patrón de cada candidato y quedándose con la cadena de texto más larga que haya coincidido:
```csharp
private static (T Candidate, string Pattern)? FindLongestMatch<T>(string concept, IReadOnlyList<T> candidates, Func<T, IReadOnlyList<string>> patternsOf)
```
Genérica sobre `T` porque la misma lógica sirve tanto para `CatalogItem` como para `CatalogKindHint` — las dos tienen su propia lista de `BankPatterns`, aunque no compartan ningún tipo base.

**Dos formas de coincidir, no una sola.** Los patrones normales (`NETFLIX`, `MOVISTAR`...) tienen que aparecer como palabra completa, nunca como un trozo de una palabra más larga — y los que terminan en `*` (`GOOGLE *`) se comparan como un prefijo literal, con el asterisco incluido tal cual, porque los propios conceptos de Google llegan del banco con ese carácter de verdad:
```csharp
private static bool MatchesPattern(string concept, string pattern) =>
    pattern.EndsWith('*') ? concept.StartsWith(pattern, StringComparison.Ordinal) : ContainsAsWord(concept, pattern);
```
**Por qué "palabra completa" no se implementa con `\b` de expresiones regulares.** Varios patrones reales terminan en un signo de puntuación — "C.P." — y `\b` solo existe en la frontera entre un carácter de palabra y uno que no lo es; dos caracteres que no son de palabra seguidos (el punto final de "C.P." y el espacio que viene después) nunca producen esa frontera, así que una `\b` literal rechazaría "C.P. COMUNIDAD" por error. `ContainsAsWord` comprueba directamente, carácter a carácter, que ni el de antes ni el de después del hueco encontrado sean letra o dígito — funciona igual sin que importe con qué termine el patrón.

**Por qué esta comprobación de "palabra completa" se aplica a todos los patrones por igual, no solo a los que el apartado 10.3 señala como "cortos o ambiguos" (`DIR`, `O2`, `HBO`...).** Mantener una lista aparte de "estos sí necesitan límite de palabra, estos no" sería un dato más que mantener sincronizado con el catálogo, para ningún beneficio real: un patrón ya inequívoco como `NETFLIX` se comporta exactamente igual tanto si se compara como palabra completa como si se compara como subcadena cualquiera, en cualquier concepto bancario real. Aplicarlo siempre es más simple y nunca cambia el resultado de los patrones que no lo necesitaban.

**Luz o gas, el caso de dos letras del catálogo que se pisan.** `DisambiguateLuzOrGas` solo actúa cuando el elemento ya encontrado es, literalmente, `"luz"` o `"gas"` — para cualquier otro elemento, devuelve `match.Item` tal cual, sin tocar nada. Quita del concepto el texto exacto del patrón que ganó (`normalizedConcept.Replace(match.Pattern, "")`) y mira qué queda: si aparece "LUZ", "ELECTRICIDAD" o "ELECTRICA", el elemento final es `luz`; si aparece "GAS", es `gas`; si no hay ninguna pista, se queda con el elemento que ya había ganado por patrón — tal cual el apartado 9.6, en ese orden (electricidad se comprueba antes que gas, así que un texto que mencionara las dos cosas a la vez — "GAS & POWER... ELECTRICIDAD", el ejemplo real del catálogo — se queda en luz).

**La subida de confianza a `High` por catálogo vive aquí, no en `SeriesClassifier`** (que no tiene ningún `CatalogDocument` a mano — mini-fase E3). `ApplyCatalogConfidenceBump` solo puede subir la confianza, nunca bajarla: si ya hay coincidencia de catálogo, 2 o más cargos y la serie es regular, el resultado siempre es `High`, sin importar lo que `SeriesClassifier` hubiera decidido por contenido. La otra subida del apartado 9.6 ("coincidencia con catálogo con 1 solo cargo" → `Medium`) **no** vive aquí: un cargo suelto nunca pasa por `SeriesClassifier` en absoluto (el apartado 9.6 solo clasifica grupos "con 2 o más cargos"), así que no hay ninguna confianza de partida que subir — ese caso es uno de los "casos especiales" del apartado 9.6, que se resuelve entero en la mini-fase E5.

### `SeriesMerging.cs` (apartado 9.6, la otra mitad del catálogo) — E4

```csharp
public static IReadOnlyList<(ChargeSeries Series, CatalogItem? Item)> MergeByCatalog(IReadOnlyList<(ChargeSeries Series, CatalogItem? Item)> seriesWithCatalog)
```

**Solo se agrupa por `CatalogItem`, nunca por `CatalogKindHint`.** Un `kindHint` solo fija un tipo (`Insurance`, `Tax`...), no un servicio concreto — agrupar por él fundiría, por ejemplo, el seguro del hogar y el del coche de dos compañías distintas que coincidieran con el mismo `kindHint` genérico de seguros, aunque sean contratos completamente distintos. Por eso la clave de agrupación es `Item!.Id`, y las entradas sin `Item` (solo con `KindHint`) nunca participan en la fusión.

**Corrección de la mini-fase G4: el tipo de retorno pasó de `IReadOnlyList<ChargeSeries>` a `IReadOnlyList<(ChargeSeries, CatalogItem?)>`.** La primera versión (mini-fase E4) devolvía solo las series, sin decir con qué elemento del catálogo había quedado cada una — bastaba para las pruebas unitarias de esa mini-fase, pero no para encadenarla de verdad: al conectar la pieza completa en `SessionDetection` (G4), hacía falta saber qué `CatalogItem` corresponde a **cada** serie del resultado, fusionada o no, para poder llamar a `DetectionAssembly.Assemble` — y esa información se perdía sin remedio en cuanto `MergeByCatalog` devolvía solo `ChargeSeries`. Llevar el `CatalogItem?` en el mismo resultado, para todas las entradas por igual, cierra ese hueco sin inventar ningún tipo nuevo.

**"Forman una única serie regular" no se comprueba con `SeriesClassifier.Classify(...).IsRegular`, sino volviendo a pasar los cargos combinados por `SeriesSplitting` (mini-fase E2).** La primera idea (mirar solo si la combinación es "regular") tiene el mismo problema que ya apareció en el diseño de E2: dos suscripciones de Apple genuinamente distintas, una el día 5 y otra el día 20, al mezclar sus cargos producen un patrón que *parece* quincenal — y `IsRegular` lo aceptaría como "regular" sin más, fusionando dos cobros que en realidad son distintos. Volver a pasar la combinación por `SeriesSplitting` es una prueba más exigente y ya validada: un cambio de texto real a mitad de periodo (mismo día, mismo importe o compatible, sin ninguna colisión real que separar) se recompone en una sola serie; dos servicios de verdad distintos se vuelven a separar exactamente igual que si nunca se hubieran mezclado. Solo cuando `SeriesSplitting.Split` devuelve **una única serie** se acepta la fusión.

### `RecurringChargeDetection.cs` (apartado 9.6, pasos 4 y 5) — E5, el último sub-paso de la mini-fase E

```csharp
public sealed record RecurringChargeDetection(
    string DetectionId, string Name, ExpenseKind Kind, string AccentColor, string Icon,
    int IntervalCount, IntervalUnit IntervalUnit, AmountMode AmountMode, decimal Amount,
    DateOnly AnchorDate, int? ActiveMonthsSuggestion, RecurrenceConfidence Confidence,
    string BankConcept, IReadOnlyList<Movement> Movements, string? CatalogId);

public static RecurringChargeDetection? Assemble(ChargeSeries series, CatalogMatch? catalogMatch, string detectionId)
```

Los 12 campos del paso 5, exactamente. `DetectionId` lo asigna quien llama (la sesión de importación, mini-fase G) — esta función sigue siendo pura, sin generar ningún `Guid` ni ningún otro dato no determinista por su cuenta, igual que el resto de `Import/`.

**Corrección de la mini-fase G4: ya no hay un `resolvedItem` aparte — todo sale de `catalogMatch.Item`/`catalogMatch.KindHint`.** La versión de la mini-fase E5 recibía el `CatalogItem?` ya resuelto como parámetro propio, separado del `CatalogMatch?` que solo servía para la subida de confianza — una separación que parecía razonable hasta que `SessionDetection` (G4) reveló el problema real: **la mayoría de los elementos anuales del catálogo (los seguros, el ejemplo que pone el propio apartado 9.6) no tienen ningún `bankPattern` propio** — según el apartado 10.2, su único patrón de reconocimiento viene de los `kindHints`. Con el diseño antiguo, que exigía un `CatalogItem` concreto para el primer caso especial, un cargo único de MAPFRE nunca habría llegado a proponerse como seguro anual — ni siquiera de forma genérica — porque esa coincidencia nunca pasa de ser un `kindHint`, jamás un elemento identificado. Ver más abajo cómo quedó resuelto.

**Transferencias (el tercer caso especial del apartado 9.6) no necesitan ningún código.** "No se descartan por ser transferencias... se aplica el mismo test de regularidad" ya es, literalmente, lo que pasa sin tocar nada: `ConceptGrouping` quita "TRANSFERENCIA A"/"TRANSF." como un prefijo habitual más (apartado 9.6, paso 1), así que un alquiler pagado por transferencia normaliza a, por ejemplo, "MARIA LOPEZ" y se agrupa, separa en series y clasifica exactamente igual que un recibo cualquiera. Un test de extremo a extremo (`Assemble_DetectsARentPaidByTransfer_LikeAnyOtherFixedExpense`) encadena `ConceptGrouping` → `SeriesSplitting` → `DetectionAssembly` para dejarlo documentado, no para probar ninguna lógica nueva.

**El primer caso especial — un cargo único de un elemento anual del catálogo — acepta tanto un `CatalogItem` concreto como un `CatalogKindHint`**, a diferencia del segundo. Es el único camino de `Assemble` que nunca llama a `SeriesClassifier`: con un solo cargo no hay ninguna fecha consecutiva de la que sacar un intervalo o una regularidad, así que ese paso entero se salta.
```csharp
(int Count, IntervalUnit Unit)? annual = item is { IntervalUnit: IntervalUnit.Year }
    ? (item.IntervalCount, item.IntervalUnit)
    : hint is { IntervalUnit: IntervalUnit.Year } ? (hint.IntervalCount, hint.IntervalUnit) : null;

if (annual is not { } annualInterval) { return null; }
```
Al revés que la primera versión (mini-fase E5), que exigía un `item` concreto, aceptar también un `hint` es lo que de verdad hace falta en la práctica: "un seguro" es, literalmente, el ejemplo que pone el apartado 9.6 para este caso especial, y en el catálogo real casi ningún seguro tiene `bankPatterns` propios — MAPFRE, AXA... solo aparecen en el `kindHint` genérico de seguros (apartado 10.2). Exigir un elemento concreto habría dejado este caso especial casi sin usarse nunca para el ejemplo que el propio apartado 9.6 pone por delante. El elemento gana si, por lo que sea, coincidieran los dos a la vez (en la práctica nunca pasa en este pipeline, pero mantiene la misma prioridad que en todas partes: lo específico antes que la pista genérica).

Si ninguno de los dos da un intervalo anual, **no hay ninguna propuesta en absoluto** — `Assemble` devuelve `null`. Un cargo suelto sin esa pista no tiene manera de distinguirse de un gasto puntual cualquiera (la compra de un billete de avión, por ejemplo), así que no se propone como gasto fijo.

**El segundo caso especial — 2 cargos de catálogo que no encajan en ningún intervalo — sigue exigiendo un `CatalogItem` concreto**, y se comprueba antes de aplicar la subida de confianza por catálogo, no después:
```csharp
if (charges.Count == 2 && classification.Interval is null && item is not null)
{
    // intervalo y confianza Medium directamente — nunca pasa por ApplyCatalogConfidenceBump
}
```
Esta vez sí hace falta el elemento, no basta un `hint`: "el intervalo y los meses por defecto del catálogo" (apartado 9.6) necesita un `ActiveMonths` de verdad, un campo que un `CatalogKindHint` ni siquiera tiene. El motivo de comprobarlo *antes* de la subida de confianza genérica es sutil: con solo 2 cargos, `SeriesClassifier.IsRegular` es **siempre verdadero** cuando no hay intervalo asignado (la rama genérica del ±20 % compara el único hueco consigo mismo, y la diferencia siempre es 0) — así que, si este caso se dejara caer en `CatalogMatching.ApplyCatalogConfidenceBump` (que solo mira "2+ cargos, regular y hay coincidencia", sin distinguir elemento de pista), el IBI fraccionado subiría a `High` en vez de quedarse en el `Medium` que pide, de forma explícita, el apartado 9.6 para este caso exacto.

**El importe mostrado trata "sin clasificar todavía" (el cargo único) e "irregular" igual que "variable"**, no como un tercer camino propio:
```csharp
private static (AmountMode Mode, decimal Amount) DetermineDisplayAmount(IReadOnlyList<Movement> charges, AmountClassification? amountClassification)
{
    if (amountClassification is AmountClassification.Fixed or null) { return (AmountMode.Fixed, Math.Abs(charges[^1].Amount)); }
    var lastThree = charges.TakeLast(3).Select(charge => Math.Abs(charge.Amount)).ToList();
    return (AmountMode.Variable, Math.Round(lastThree.Average(), 2));
}
```
El apartado 9.6 solo contempla `amountMode: Fixed o Variable` para la propuesta final — no existe un `AmountMode.Irregular` que mostrar al usuario. Para una serie que `SeriesClassifier` marcó como `Irregular`, lo más honesto que se puede enseñar es la media de los últimos cargos, exactamente la misma fórmula que ya usa el caso `Variable` — de ahí que el `if` trate ambos casos como "no es fijo" sin necesitar una tercera rama. Un cargo único (`amountClassification: null`, el caso especial del anual) cae en la rama `Fixed` por una razón distinta: con un solo valor no hay nada que varíe, así que es trivialmente fijo.

**Cuando el contenido no asigna ningún intervalo con nombre y tampoco aplica ningún caso especial**, la propuesta final igualmente necesita algo que enseñar en `intervalCount`/`intervalUnit` — el apartado 9.6 no dice qué mostrar ahí para el cajón de "probablemente no son gastos fijos":
```csharp
var interval = classification.Interval ?? new IntervalAssignment((int)Math.Round(classification.MedianGapDays), IntervalUnit.Day);
```
En vez de dejar esos dos campos sin sentido, se usa la mediana real de días entre cargos como un intervalo "en días" meramente informativo — `SeriesClassification.MedianGapDays` se añadió en la mini-fase E3 justo para que esta mini-fase pudiera usarlo aquí. El pedido, el orden y el límite de 10 de ese cajón ("ordenados por número de cargos, máximo 10") **no** son cosa de `Assemble`, que solo ve una serie cada vez — eso le toca a quien junte todas las propuestas de la sesión completa, en la mini-fase G.

**El nombre, cuando no hay catálogo, sale del concepto normalizado puesto en formato título** — y solo entonces, nunca cuando hay coincidencia de catálogo:
```csharp
var name = item?.Name ?? ToTitleCase(ConceptGrouping.Normalize(charges[0].Concept));
```
Usar el primer cargo de la serie (`charges[0]`) para sacar el concepto normalizado es seguro incluso después de una fusión de la mini-fase E4: una serie fusionada siempre tiene un `CatalogItem` (es la única razón por la que `SeriesMerging` la fusionó), así que `item` nunca es `null` en ese caso — la rama del texto normalizado solo se ejecuta con series que nunca se fusionaron, donde todos los cargos comparten, por construcción, el mismo concepto normalizado.

**`kind`, `accentColor` e `icon` tienen, cada uno, su propia cadena de prioridad — elemento, luego pista, luego el valor por defecto del tipo (apartado 4.9).** Corrección de la mini-fase G4: la versión de E5 solo sabía caer en los valores fijos de `Other`, sin ningún paso intermedio para un `kindHint`:
```csharp
private static readonly IReadOnlyDictionary<ExpenseKind, (string AccentColor, string Icon)> DefaultsByKind = new Dictionary<...>
{
    [ExpenseKind.Subscription] = ("#8C9BB4", "play"),
    [ExpenseKind.Utility] = ("#F5B437", "bolt"),
    [ExpenseKind.Insurance] = ("#50BEAA", "shield"),
    [ExpenseKind.Tax] = ("#B4B9C8", "landmark"),
    [ExpenseKind.Fee] = ("#E65A82", "receipt"),
    [ExpenseKind.Loan] = ("#9678DC", "bank"),
    [ExpenseKind.Other] = ("#8F99AA", "receipt"),
};

var kind = item?.Kind ?? hint?.Kind ?? ExpenseKind.Other;
var (defaultAccentColor, defaultIcon) = DefaultsByKind[kind];
...
item?.AccentColor ?? defaultAccentColor,
item?.Icon ?? hint?.Icon ?? defaultIcon,
```
La tabla es la del apartado 4.9 entera, no solo la fila de `Other` — hace falta un valor por defecto para **cualquier** tipo, porque ahora `kind` puede salir de un `hint` (que sí trae su propio `Kind`, p. ej. `Insurance` para el MAPFRE de arriba) sin que ese `hint` traiga ningún color consigo (`CatalogKindHint` no tiene campo `AccentColor`, solo `Icon`). Por eso `AccentColor` salta directamente del elemento al valor por defecto del tipo, sin pasar por el `hint`, mientras que `Icon` sí consulta al `hint` de por medio — cada propiedad cae exactamente hasta donde hay un dato de verdad, ni un paso más ni uno menos.

---

## `AnnualSuggestions.cs` (apartado 9.7) — Fase 4, mini-fase F

```csharp
public sealed record AnnualSuggestionsResult(IReadOnlyList<CatalogItem> Items, int CoveredMonths);

public static AnnualSuggestionsResult Suggest(IReadOnlyList<Movement> sessionMovements, IReadOnlySet<string> detectedCatalogIds, CatalogDocument catalog)
```

"Si el periodo cubierto por la sesión es menor de 13 meses, se proponen los elementos del catálogo con `suggestIfMissing: true` que no se hayan detectado" — un seguro anual, Amazon Prime o el IBI simplemente no tienen ocasión de aparecer en un extracto de seis meses, así que su ausencia no significa nada por sí sola. `detectedCatalogIds` lo construye quien llama (típicamente, los `CatalogId` no nulos de las `RecurringChargeDetection` que ya salieron de la mini-fase E) — esta función no sabe nada de detecciones, solo de qué identificadores hay que descartar.

**Por qué el límite es 13 meses, no 12.** Una sesión que cubre exactamente un año natural completo (12 meses de calendario) ya ha tenido ocasión de ver cualquier cobro anual de verdad — así que hace falta superar ese año completo, no solo igualarlo, para dejar de sugerir. `MonthsBetween` cuenta los meses de calendario que toca el rango, inclusive en los dos extremos ("de enero a junio" son 6 meses, no 5).

`AnnualSuggestionsResult` lleva también `CoveredMonths`, no solo la lista — el texto explicativo de la interfaz ("con seis meses de movimientos...") necesita ese número exacto, y esta función es quien ya lo ha calculado; repetir el cálculo en la capa de presentación sería duplicar lógica para ningún beneficio.

---

## `FileAnalysis.cs` — Fase 4, mini-fase G1

```csharp
public sealed record FileAnalysisResult(
    IReadOnlyList<string> SheetNames, string SelectedSheetName, int RowCount, IReadOnlyList<string> Columns,
    ColumnMapping Mapping, bool UsedSavedProfile, DateOnly? DateFrom, DateOnly? DateTo,
    IReadOnlyList<Movement> SampleRows, int SkippedRows, IReadOnlyList<Movement> Movements);

public static FileAnalysisResult Analyze(byte[] content, IReadOnlyList<ImportProfile> savedProfiles, string? sheetName = null, ColumnMapping? mapping = null)
```

La raíz de composición de G1: ata `SpreadsheetReader` (A), la selección de hoja (9.2, pospuesta hasta ahora porque dependía de `HeaderDetection`), `HeaderDetection`/`ColumnDetection`/`SavedImportProfiles` (C, esta vez con perfiles de verdad en vez de la lista vacía con la que se probaba antes) y `MovementNormalization` (D) en una sola función, por fichero. Sigue siendo pura — recibe los bytes del fichero y la lista de perfiles ya leída de la base de datos como simples datos; quien la llama (la capa `Imports/`) es quien toca `IMemoryCache` y el `DbContext`, no esta función.

**La selección de hoja, pendiente desde la mini-fase A, es exactamente tan sencilla como "cabecera detectable + más filas":**
```csharp
var candidates = spreadsheet.Sheets.Select(sheet => (Sheet: sheet, Header: HeaderDetection.Detect(sheet.Rows))).ToList();
var withHeader = candidates.Where(candidate => candidate.Header.HeaderRowIndex is not null).ToList();
var pool = withHeader.Count > 0 ? withHeader : candidates;
return pool.OrderByDescending(candidate => candidate.Sheet.Rows.Count).First().Sheet;
```
"Si hay varias hojas, elige la que tenga más filas con cabecera detectable" (apartado 9.2) se traduce directamente: entre las hojas donde `HeaderDetection` encuentra algo, la de más filas; si ninguna tiene cabecera detectable, la hoja más grande sin más, para seguir trabajando sin cabecera en vez de rendirse.

**Los dos parámetros opcionales (`sheetName`, `mapping`) son, literalmente, lo que pide el apartado 7.4 para `PUT /api/imports/{id}/files/{fileId}/mapping`**: "corrige la asignación de columnas o la hoja". `Analyze` ya está preparada para que la mini-fase G3 la llame otra vez con estos overrides, sin necesitar ninguna función ni ninguna rama nueva — `mapping` tiene prioridad absoluta (ni siquiera consulta los perfiles guardados) y `sheetName` sustituye a la selección automática.

**Mini-fase G3 — un `mapping` manual puede llegar sin separador decimal, y `Analyze` lo rellena con el mismo criterio que usaría la detección automática:**
```csharp
if (mappingOverride is not null)
{
    var decimalSeparator = mappingOverride.DecimalSeparator ?? DetermineDecimalSeparator(dataRows, mappingOverride);
    return (mappingOverride with { DecimalSeparator = decimalSeparator }, false);
}
```
`PUT .../mapping` (apartado 7.4) solo pide corregir **columnas** — el usuario dice "esta es la columna de importe", no "y el separador es la coma". Construir el `ColumnMapping` a mano en el controller con `DecimalSeparator: null` y dejar que `Analyze` lo calcule a partir del contenido de la columna de importe (o cargo/abono) ya elegida evita que `ImportsController` tenga que reimplementar `AmountParsing.DetermineDecimalSeparator` por su cuenta — la misma regla de "ninguna pista, por defecto la coma" se aplica aquí igual que en `ColumnDetection`. El `with` de los *records* de C# crea una copia solo con ese campo cambiado, sin tocar ninguno de los demás (incluida la `Confidence` que ya traía el override).

**`sampleRows` (apartado 7.4) son, directamente, los primeros `Movement` de la lista ya normalizada** — la forma que pide la especificación (`{ "date", "concept", "amount" }`) coincide exactamente con la de `Movement`, así que no hace falta ningún tipo nuevo solo para las filas de muestra.

---

## `SessionDetection.cs` — Fase 4, mini-fase G4

```csharp
public sealed record SessionDetectionResult(
    IReadOnlyList<RecurringChargeDetection> Detections,
    IReadOnlyList<RecurringChargeDetection> Discarded,
    AnnualSuggestionsResult AnnualSuggestions);

public static SessionDetectionResult Detect(IReadOnlyList<Movement> sessionMovements, CatalogDocument catalog)
```

La raíz de composición del apartado 9.6/9.7 enteros, sobre los movimientos de **toda** la sesión (no de un fichero): deduplica (D), agrupa por concepto (E1), separa en series (E2), empareja con el catálogo y desambigua luz/gas (E4), funde series renombradas a mitad de periodo (E4), ensambla cada propuesta final (E5), y sugiere los anuales que falten (F) — todo ello ya construido y probado por separado; esta función solo decide el orden y ata cada pieza con la siguiente.

**Por qué los candidatos a fusión y el resto se separan antes de llamar a `SeriesMerging`, en vez de pasarle la lista entera:**
```csharp
var mergeCandidates = seriesWithMatch.Where(entry => entry.Match?.Item is not null).Select(entry => (entry.Series, Item: entry.Match!.Item)).ToList();
var passThrough = seriesWithMatch.Where(entry => entry.Match?.Item is null).ToList();
```
`SeriesMerging.MergeByCatalog` nunca fusiona nada sin un `CatalogItem` concreto (ver su propia sección, más arriba) — así que una entrada que solo coincidió con un `kindHint`, o que no coincidió con nada, pasa de largo sin tocar `SeriesMerging` en absoluto, y conserva su `CatalogMatch` original intacto (con su `KindHint`, si lo tiene) para pasárselo tal cual a `DetectionAssembly.Assemble`. Si se le pasara la lista entera a `MergeByCatalog`, el resultado solo traería de vuelta el `Item` (ver la corrección de G4 en la sección de `SeriesMerging.cs`), y cualquier `KindHint` de las entradas sin elemento se perdería por el camino — justo el dato que ahora mismo hace falta para detectar un seguro anual por `kindHint` (la corrección de G4 en `RecurringChargeDetection.cs`).

**El emparejamiento con el catálogo resuelve luz/gas una sola vez, antes de fusionar o ensamblar nada:**
```csharp
private static CatalogMatch? ResolveCatalogMatch(string normalizedConcept, CatalogDocument catalog)
{
    var match = CatalogMatching.Match(normalizedConcept, catalog);
    if (match?.Item is null) { return match; }
    var resolvedItem = CatalogMatching.DisambiguateLuzOrGas(match, normalizedConcept, catalog);
    return match with { Item = resolvedItem };
}
```
El `CatalogMatch` que sale de aquí ya lleva el elemento **final** (luz o gas, si tocaba cambiarlo) — todo lo que viene después (`SeriesMerging`, `DetectionAssembly`) solo necesita leer `match.Item`, sin volver a llamar a `DisambiguateLuzOrGas` ni saber que esa ambigüedad existe siquiera.

**La subida de confianza por catálogo solo llega hasta donde el `CatalogMatch` original llegaba.** Para las series fusionadas, se construye un `CatalogMatch` nuevo con el elemento compartido (`new CatalogMatch(item, null, "")`) — el `Pattern` vacío no importa, `ApplyCatalogConfidenceBump` nunca lo mira; para las que pasaron de largo, se reutiliza el `CatalogMatch` que ya tenían, `kindHint` incluido. Esto significa que un cargo que solo coincidió con un `kindHint` **sí** puede subir a `High` si además es regular y tiene 2 o más cargos — a diferencia de los dos casos especiales de `DetectionAssembly` (que, salvo el primero desde la corrección de G4, exigen un elemento concreto), la subida de confianza genérica nunca distinguió entre elemento y pista, y aquí se mantiene así a propósito: "coincidencia con catálogo" (apartado 9.6) es, en sentido literal, justo lo que un `kindHint` ya es.

**El cajón de "probablemente no son gastos fijos" se ordena y recorta aquí, no en `DetectionAssembly`** — tal cual se dejó anotado en la mini-fase E5, porque `Assemble` solo ve una serie cada vez y no puede comparar cargos entre series distintas:
```csharp
var topDiscarded = discarded.OrderByDescending(detection => detection.Movements.Count).Take(MaxDiscardedCount).ToList();
```
`MaxDiscardedCount` es 10, el límite literal del apartado 9.6, paso 3.

---

## `ChargeDedupKey.cs` (apartado 9.8) — Fase 4, mini-fase H1 (desde H2, también al fusionar con un gasto ya existente)

```csharp
public static string Compute(DateOnly date, decimal amount, string concept)
{
    var normalizedConcept = TextNormalization.Normalize(concept);
    var input = $"{date:yyyy-MM-dd}|{amount.ToString(CultureInfo.InvariantCulture)}|{normalizedConcept}";
    var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
    return Convert.ToHexStringLower(hash);
}
```

"`DedupKey` = SHA-256 de `fecha|importe|concepto normalizado`" (apartado 9.8), tal cual — la clave que deja que un extracto que se solape con uno ya importado **en una sesión anterior** no duplique sus cobros al confirmarlos. Es la misma idea que `MovementNormalization.Deduplicate` (mini-fase D), pero un escalón más adelante: aquella deduplicaba movimientos dentro de la misma sesión, antes de guardar nada; esta deja una huella en la base de datos (`ChargeRecord.DedupKey`) para que una sesión *futura*, con ficheros que vuelvan a cubrir el mismo periodo, también pueda reconocer los cobros que ya existen.

**"Concepto normalizado" aquí es `TextNormalization.Normalize`, no la normalización más agresiva del apartado 9.6** (la de `ConceptGrouping`, que quita referencias, máscaras y prefijos para poder *agrupar* conceptos distintos bajo un mismo servicio). Esta clave no agrupa nada, identifica un cobro concreto — así que debe ser sensible a sus diferencias de verdad (dos recibos de IBERDROLA con referencias de pago distintas siguen siendo dos cobros distintos si uno es de enero y otro de febrero) y solo insensible a lo que es puro ruido de formato (mayúsculas, tildes, espacios). Es la misma elección que ya hizo `MovementNormalization.Deduplicate` para el mismo propósito.

**El importe que entra en la clave es el que de verdad se va a guardar en `ChargeRecord.Amount` — positivo**, no el `Movement.Amount` en negativo con el que se trabaja durante toda la detección. Quien llama (`ImportsController.AddNewChargesAsync`, usada tanto al crear un gasto nuevo como al fusionar con uno existente, mini-fases H1-H2) ya le pasa `Math.Abs(movement.Amount)`, nunca el valor crudo — así la clave calculada aquí coincide exactamente con la que produciría una futura sesión viendo el mismo cobro, sin tener que recordar en qué signo venía cada uno.

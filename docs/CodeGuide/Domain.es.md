# 🔬 Guía de Código — `Domain/`

[← Índice](./CodeGuide.es.md)

Las entidades de dominio son el único sitio del código con permiso para decidir si un dato es válido. Ninguna tiene setters públicos en sus propiedades (`private set` en todas) — la única forma de cambiar algo es a través de un método que, por dentro, aplica la regla correspondiente.

---

## Enums (`Domain/enum/`)

Los seis enums del apartado 4.2 de la especificación. Sustituyen a los dos que tenía el backend original, `BillingCycle` (`Day`/`Monthly`/`Yearly`) y `SubscriptionStatus` (`Active`/`Paused`/`Cancelled`) — borrados en la Fase 1 junto con `Subscription`, la única entidad que los usaba. A diferencia de aquellos (que EF Core guardaba como el número entero de su posición), estos seis se guardan **como texto** en la base de datos (`"Insurance"`, no `2`) — lo configura `SubscriptionManagerDbContext.ConfigureConventions` (ver [Persistence.es.md](./Persistence.es.md)), no cada `*Configuration.cs` por separado.

```csharp
public enum ExpenseKind
{
    Subscription,
    Utility,
    Insurance,
    Tax,
    Fee,
    Loan,
    Other
}
```
Sustituirá a la tabla `Category`. Irá en el campo `Kind` de `RecurringExpense` — a diferencia de `Category`, no es una entidad con su propio `Id` y su propio CRUD: es un valor cerrado, fijado por la propia especificación, que vive directamente dentro del gasto. Esto también evita el problema que tiene hoy `Category` con `OnDelete(DeleteBehavior.Restrict)` (no poder borrar una categoría mientras la use alguna suscripción) — un `ExpenseKind` no se puede "borrar" porque no es una fila, es un valor del enum.

```csharp
public enum ExpenseStatus
{
    Active,
    Paused,
    Cancelled
}
```
El sustituto directo de `SubscriptionStatus`, mismos tres valores, para el campo `Status` de `RecurringExpense`.

```csharp
public enum IntervalUnit
{
    Day,
    Week,
    Month,
    Year
}
```
Sustituye a `BillingCycle`, pero no solo: por sí solo no expresa toda la periodicidad. Va siempre junto a `IntervalCount` (un `int`, 1–365) en `RecurringExpense` — la pareja `(IntervalCount, IntervalUnit)` es lo que permite expresar "cada 3 meses" o "cada 2 semanas", algo que el `BillingCycle` actual (solo `Day`/`Monthly`/`Yearly`, sin número) no podía.

```csharp
public enum AmountMode
{
    Fixed,
    Variable,
    Approximate
}
```
Va en el campo `AmountMode` de `RecurringExpense` y decide qué otros campos de importe son relevantes: `Fixed` usa `Amount` tal cual; `Variable` usa `Amount` solo como estimación inicial, hasta que haya `ChargeRecord`s reales; `Approximate` no usa `Amount`, sino el rango `AmountMin`/`AmountMax`. Es el ejemplo más claro de un enum que no solo clasifica, sino que cambia el significado de los campos que lo acompañan.

```csharp
public enum NoticeUnit
{
    Day,
    Week,
    Month
}
```
Mismo patrón que `IntervalUnit`, pero para el preaviso de baja: va junto a `NoticeAmount` (`int?`, 1–365) en `RecurringExpense`. Sin `Year` a propósito — no tendría sentido un preaviso de cancelación de un año.

```csharp
public enum ChargeSource
{
    Manual,
    BankImport,
    WallosImport,
    Demo
}
```
Este no va en `RecurringExpense`, sino en la entidad nueva `ChargeRecord` (el cobro real, individual, todavía sin crear): su campo `Source` dice cómo se enteró la app de ese cobro en concreto — a mano, importado de un extracto bancario, migrado desde Wallos, o parte de los datos de demo. Útil, por ejemplo, para poder borrar de golpe todo lo marcado como `Demo`, o para la lógica de deduplicación al reimportar un extracto.

---

## `Domain/Entities/RecurringExpense.cs`

La entidad que sustituye a `Subscription` (apartado 4.3 de la especificación, ya borrada). Forma parte del modelo de verdad (`SubscriptionManagerDbContext` la expone como `DbSet`, con su `Configuration`), con tabla real (creada por la migración `ConvertToRecurringExpense`, ver [Persistence.es.md](./Persistence.es.md)) y un controller completo con CRUD en `/api/expenses` (`RecurringExpensesController`, ver [Controllers.es.md](./Controllers.es.md)).

```csharp
public int Id { get; private set; }

public string Name { get; private set; } = string.Empty;
public string Description { get; private set; } = string.Empty;

public ExpenseKind Kind { get; private set; }
public ExpenseStatus Status { get; private set; }

public int IntervalCount { get; private set; }
public IntervalUnit IntervalUnit { get; private set; }

public DateOnly? AnchorDate { get; private set; }
public int? ActiveMonths { get; private set; }
public DateOnly? StartDate { get; private set; }
public DateOnly? EndDate { get; private set; }
// ... el resto de campos del apartado 4.3, todos DateOnly?/decimal?/string? cuando son opcionales
```
30 propiedades en total, todas `private set` — mismo patrón que `Subscription`. Dos detalles nuevos respecto a esa:
- Las fechas de calendario (`AnchorDate`, `StartDate`, `EndDate`, `CommitmentEndDate`, `PromoEndDate`, `TrialEndDate`) son `DateOnly?`, no `DateTime?` — la especificación (apartado 4.1) separa a propósito "fecha de calendario" (`DateOnly`, sin hora ni zona) de "marca de tiempo" (`DateTime`, en UTC, para `CreatedAt`/`UpdatedAt`). `DateOnly` no tiene `Kind` — así que, a diferencia de `Subscription.StartDate`, aquí no hace falta ningún `AsUtc`: el problema que ese método resolvía (un `DateTime` sin zona) no puede darse en un tipo que nunca tuvo zona.
- `NoticeUnit NoticeUnit { get; private set; }` — la propiedad se llama igual que su tipo, igual que ya pasa con `Category Category { get; private set; }` en `Subscription`: es válido en C# (nombres de tipo y de miembro viven en "espacios" distintos que el compilador resuelve por contexto), y ya es un patrón usado en este proyecto.

```csharp
private static readonly IReadOnlySet<string> ValidIcons = new HashSet<string>
{
    "play", "music", "cloud", "box", "terminal", "code", "book", "bolt", "flame",
    "drop", "wifi", "phone", "home", "car", "shield", "heart", "paw", "building",
    "landmark", "gym", "school", "bank", "key", "receipt"
};

private static readonly IReadOnlyDictionary<ExpenseKind, (string Color, string Icon)> DefaultsByKind =
    new Dictionary<ExpenseKind, (string Color, string Icon)>
    {
        [ExpenseKind.Subscription] = ("#8C9BB4", "play"),
        // ... una entrada por cada ExpenseKind, tabla del apartado 4.9
    };
```
Dos tablas de consulta **estáticas** (una por clase, no una por instancia — no tiene sentido duplicarlas en cada `RecurringExpense` creado): el catálogo cerrado de iconos válidos del apartado 4.9, y el color/icono por defecto de cada `ExpenseKind`, también del apartado 4.9. `(string Color, string Icon)` es una **tupla con nombre** — en vez de crear una clase pequeña solo para agrupar dos strings, C# permite nombrar los elementos de una tupla (`.Color`, `.Icon`) sin declarar ningún tipo nuevo.

```csharp
public RecurringExpense(
    string name,
    ExpenseKind kind,
    string description = "",
    int intervalCount = 1,
    IntervalUnit intervalUnit = IntervalUnit.Month,
    // ... 16 parámetros opcionales más, cada uno con el valor por defecto de la tabla 4.3
    string? accentColor = null,
    string? icon = null,
    string? catalogId = null,
    bool isDemo = false)
{
    var resolvedAccentColor = accentColor ?? DefaultsByKind[kind].Color;
    var resolvedIcon = icon ?? DefaultsByKind[kind].Icon;

    EnsureIsValid(/* ... */);

    // asigna todos los campos, incluyendo:
    RemindBeforeCharge = ChargesPerYear(intervalCount, intervalUnit, activeMonths) <= 6;
    AccentColor = resolvedAccentColor;
    Icon = resolvedIcon;
    Status = ExpenseStatus.Active;
    CreatedAt = DateTime.UtcNow;
    UpdatedAt = DateTime.UtcNow;
}
```
Solo `name` y `kind` son obligatorios — los otros 23 parámetros tienen el valor por defecto que marca la tabla del apartado 4.3 (`intervalCount = 1`, `intervalUnit = Month`, `amountMode = Fixed`, `remindBeforeDeadline = true`...). Con tantos parámetros, el código que llame a este constructor casi siempre debería usar **argumentos con nombre** (`new RecurringExpense(name: "Netflix", kind: ExpenseKind.Subscription, amount: 15.99m, ...)`) en vez de posicionales — así cada valor queda claro sin tener que contar parámetros.

Dos valores se calculan **dentro** del constructor en vez de recibirse tal cual, porque ya tiene todo lo que necesita para decidirlos él solo, sin depender de ninguna pieza de la Fase 2:
- `resolvedAccentColor`/`resolvedIcon`: si quien llama no pasa un color/icono explícito (`null`, el valor por defecto del parámetro), se usa el que le corresponde a `kind` según `DefaultsByKind`. Si lo pasa, se respeta tal cual (validado después, eso sí).
- `RemindBeforeCharge`: ni siquiera es un parámetro del constructor — siempre se calcula, con `ChargesPerYear(...)` (ver abajo), a partir de datos que el propio constructor ya tiene (`intervalCount`, `intervalUnit`, `activeMonths`).

```csharp
public void ChangeStatus(ExpenseStatus newStatus)
{
    if (newStatus == Status)
    {
        throw new ArgumentOutOfRangeException("El nuevo estado no puede ser igual al actual.", innerException: null);
    }

    Status = newStatus;
    UpdatedAt = DateTime.UtcNow;
}
```
Copiado tal cual de la extinta `Subscription.ChangeStatus` (mismo rechazo del no-op, mismo truco del constructor de dos argumentos para que el mensaje quede en español puro) — solo cambia el tipo del parámetro, `ExpenseStatus` en vez de `SubscriptionStatus`.

```csharp
public PriceHistory? ChangeAmount(decimal newAmount)
{
    if (AmountMode != AmountMode.Fixed)
    {
        throw new ArgumentException("El importe solo se puede cambiar así en un gasto de importe fijo.");
    }

    var priceHistory = Amount is null ? null : new PriceHistory(this, Amount.Value, newAmount);

    Amount = newAmount;
    UpdatedAt = DateTime.UtcNow;

    return priceHistory;
}
```
El equivalente de la extinta `Subscription.ChangePrice`, con una guarda nueva y un matiz que esta entidad necesita y `Subscription` no:
- **`AmountMode != AmountMode.Fixed` → rechazo**: el apartado 4.5 dice literalmente "se crea un registro cada vez que cambia `Amount` en un gasto `Fixed`" — en `Variable`/`Approximate`, `Amount`/`AmountMin`/`AmountMax` no se "cambian" con historial, así que este método concreto no les sirve (esos modos todavía no tienen su propio método de cambio — no hace falta hasta que un controller lo pida de verdad).
- **`PriceHistory?` (anulable) en vez de `PriceHistory`**: cuando `Amount` todavía es `null` (un gasto `Fixed` **incompleto**, apartado 4.3), rellenarlo por primera vez no es "cambiar un precio" — no hay ningún precio *anterior* que registrar en el historial, es completar un dato que faltaba. En ese caso el método no lanza ni inventa un `PriceHistory` falso con un "precio anterior" que nunca existió: simplemente asigna `Amount` y devuelve `null`. El controller (`RecurringExpensesController.Update`, ver [Controllers.es.md](./Controllers.es.md)) solo añade el `PriceHistory` al `DbContext` cuando no es `null`.

El resto es idéntico a `Subscription.ChangePrice`: construye el `PriceHistory` (con el `Amount` **viejo**, todavía en la propiedad, cuando existe) antes de tocar `Amount`, para que si `PriceHistory` rechaza el cambio (p. ej. mismo importe que el actual — ver [`PriceHistory.cs`](#domainentitiespricehistorycs) más abajo), `Amount` nunca llegue a actualizarse.

```csharp
public void UpdateDetails(
    string name,
    ExpenseKind kind,
    string description,
    int intervalCount,
    IntervalUnit intervalUnit,
    // ... 13 parámetros más, uno por cada campo editable
    string accentColor,
    string icon,
    string? catalogId)
{
    EnsureIsValid(
        name, description, intervalCount, intervalUnit, activeMonths, startDate, endDate,
        Amount, AmountMin, AmountMax, // <- los valores ACTUALES, sin cambiar
        earlyCancellationFee, priceAfterPromo, noticeAmount, noticeUnit, accentColor, icon, catalogId);

    Name = name;
    Kind = kind;
    // ... asigna el resto de parámetros a sus propiedades
    UpdatedAt = DateTime.UtcNow;
}
```
Actualiza **todo salvo** `Status` (tiene su propio método, arriba) y la familia de campos de importe — `AmountMode`, `Amount`, `AmountMin`, `AmountMax` ni siquiera son parámetros de este método. Es la misma decisión que ya tomaba `Subscription.UpdateDetails` al no aceptar un `price`: cambiar el importe de un gasto `Fixed` tiene que generar un `PriceHistory` (apartado 4.5), así que se hace solo a través del método dedicado de arriba, `ChangeAmount`.

El detalle que repite el mismo truco que `Subscription.UpdateDetails` usaba con `Price`: `EnsureIsValid` sigue necesitando `Amount`/`AmountMin`/`AmountMax` para comprobar sus reglas (que no sean negativos, que `AmountMax ≥ AmountMin`...), pero como este método no los cambia, se le pasan los valores **que la entidad ya tiene** (`Amount`, no un parámetro `amount`) — así la validación sigue siendo completa sin que este método tenga que preocuparse de un campo que no le toca tocar.

```csharp
public bool IsIncomplete => MissingFields.Count > 0;

public IReadOnlyList<string> MissingFields
{
    get
    {
        var missing = new List<string>();

        if (AnchorDate is null)
        {
            missing.Add(nameof(AnchorDate));
        }

        switch (AmountMode)
        {
            case AmountMode.Fixed:
            case AmountMode.Variable:
                if (Amount is null) { missing.Add(nameof(Amount)); }
                break;
            case AmountMode.Approximate:
                if (AmountMin is null) { missing.Add(nameof(AmountMin)); }
                if (AmountMax is null) { missing.Add(nameof(AmountMax)); }
                break;
        }

        return missing;
    }
}
```
Dos **propiedades calculadas**: no guardan nada (no hay ningún campo de respaldo), se recalculan cada vez que se leen, a partir de los demás campos. Son la pieza que decide si un gasto es "incompleto" en el sentido del apartado 4.3 — y, a propósito, **no** son parte de `EnsureIsValid`: a un `RecurringExpense` le puede faltar `AnchorDate`, o el `Amount` en modo `Fixed`, y aun así se guarda sin problema — solo que no contará en ningún total, previsión ni calendario hasta que se completen. Es una distinción deliberada entre "inválido" (el constructor lo rechaza, nunca llega a existir) e "incompleto" (existe, se puede consultar y editar, y la API lo marca con `isIncomplete: true`/`missingFields` en la respuesta real de `/api/expenses` (ver [Controllers.es.md](./Controllers.es.md) y [Dtos.es.md](./Dtos.es.md)). `nameof(AnchorDate)` da el string `"AnchorDate"` sin escribirlo a mano — si la propiedad se renombrara algún día, esto se actualizaría solo, en vez de quedar un string suelto desincronizado.

Nótese que esto, tal cual, EF Core intentaría mapearlas como si fueran columnas de la tabla (una propiedad pública con captador es, por defecto, "parte del modelo" para EF Core) — por eso `RecurringExpenseConfiguration` las ignora explícitamente: `builder.Ignore(expense => expense.IsIncomplete); builder.Ignore(expense => expense.MissingFields);` (ver [Persistence.es.md](./Persistence.es.md)).

```csharp
internal static decimal ChargesPerYear(int intervalCount, IntervalUnit intervalUnit, int? activeMonths)
{
    var chargesPerYear = intervalUnit switch
    {
        IntervalUnit.Day => 365m / intervalCount,
        IntervalUnit.Week => 52m / intervalCount,
        IntervalUnit.Month => 12m / intervalCount,
        IntervalUnit.Year => 1m / intervalCount,
        _ => throw new ArgumentOutOfRangeException("Unidad de intervalo no soportada.", innerException: null)
    };

    if (activeMonths is not null && intervalUnit != IntervalUnit.Year)
    {
        chargesPerYear *= BitOperations.PopCount((uint)activeMonths.Value) / 12m;
    }

    return chargesPerYear;
}
```
Implementa la fórmula `chargesPerYear` completa del apartado 5.3 — no solo "la mitad para `RemindBeforeCharge`" como cuando se escribió por primera vez: en la Fase 2 (mini-fase B), `Calculation/ExpenseCostCalculator.cs` empezó a necesitar exactamente esta misma fórmula para el coste anual/mensual "de verdad", así que se cambió de `private` a `internal` para reutilizarla desde ahí, en vez de mantener dos copias que, con el tiempo, podrían divergir (ver [Calculation.es.md](./Calculation.es.md)). `365m / intervalCount`: el sufijo `m` marca un literal `decimal` (en vez de `double`) — necesario porque `intervalCount` es `int` y, sin el sufijo, `365 / intervalCount` haría división de **enteros** (truncando el resultado) en vez de la división decimal que hace falta aquí. `BitOperations.PopCount((uint)activeMonths.Value)` cuenta cuántos bits a `1` tiene la máscara de meses activos — es decir, cuántos meses están marcados — sin tener que escribir un bucle a mano; dividir por `12m` da la fracción del año que esos meses representan (el ejemplo del IBI del apartado 5.3: 2 meses activos de 12 → cobros × 2/12).

```csharp
private static void EnsureIsValid(/* ... 17 parámetros ... */)
{
    if (string.IsNullOrWhiteSpace(name)) { throw new ArgumentException("El nombre no puede estar vacío."); }
    if (name.Length > 100) { throw new ArgumentOutOfRangeException("El nombre no puede superar los 100 caracteres.", innerException: null); }
    // ... una comprobación por regla del apartado 4.3, mismo estilo que Subscription.EnsureIsValid
    if (activeMonths is not null)
    {
        if (intervalUnit == IntervalUnit.Year) { throw new ArgumentOutOfRangeException("Los meses activos no se pueden usar con una unidad de intervalo anual.", innerException: null); }
        if (activeMonths is < 1 or > 0b1111_1111_1111) { throw new ArgumentOutOfRangeException("Los meses activos deben marcar al menos un mes válido.", innerException: null); }
    }
    if (noticeAmount is null != noticeUnit is null) { throw new ArgumentException("El preaviso necesita tanto la cantidad como la unidad, o ninguna de las dos."); }
    // ...
}
```
Mismo patrón que `Subscription.EnsureIsValid` (validación compartida, llamada una vez desde el constructor), pero con muchas más reglas porque la entidad tiene muchos más campos con reglas cruzadas entre sí. Tres detalles de sintaxis nuevos respecto a `Subscription`:
- `0b1111_1111_1111` — un literal **binario** (prefijo `0b`), con guiones bajos solo como separador visual cada 4 bits (no cambian el valor, es puramente legibilidad) — 12 unos, uno por cada mes del año, el valor máximo posible de la máscara de bits `ActiveMonths`.
- `activeMonths is < 1 or > 0b1111_1111_1111` — un **patrón relacional combinado**: comprueba en una sola expresión que el valor sea menor que 1 *o* mayor que el máximo, sin repetir `activeMonths` dos veces ni encadenar `||`.
- `noticeAmount is null != noticeUnit is null` — aquí el orden de evaluación importa y no es obvio a primera vista: en C#, `is` tiene **más prioridad** que `!=`, así que esto se lee como `(noticeAmount is null) != (noticeUnit is null)` — es verdadero (y por tanto lanza) exactamente cuando uno de los dos es `null` y el otro no, que es la regla "los dos o ninguno" del apartado 4.3 expresada sin un `if`/`else` explícito.

```csharp
private RecurringExpense()
{
    // Required by EF Core.
}
```
El mismo constructor privado sin parámetros que ya tiene `PriceHistory`, por el mismo motivo: EF Core lo necesita para materializar instancias leyendo filas de la base de datos, sin pasar por `EnsureIsValid`. Se usa en cada lectura real de `RecurringExpenses` — tiene que estar desde el principio, porque si se añadiera después, cualquier entidad ya guardada antes de ese momento no se podría releer.

---

## `Domain/Entities/ChargeRecord.cs`

El cobro real, individual, del apartado 4.4 — igual que `RecurringExpense`, con tabla real (`ChargeRecordConfiguration`, ver [Persistence.es.md](./Persistence.es.md)) y endpoints reales (`POST`/`DELETE /api/expenses/{id}/charges/{chargeId}`, ver [Controllers.es.md](./Controllers.es.md)).

```csharp
public int Id { get; private set; }

public int RecurringExpenseId { get; private set; }
public RecurringExpense RecurringExpense { get; private set; } = null!;

public DateOnly Date { get; private set; }
public decimal Amount { get; private set; }
public ChargeSource Source { get; private set; }

public string? BankConcept { get; private set; }
public string? DedupKey { get; private set; }

public bool IsDemo { get; private set; }
public DateTime CreatedAt { get; private set; }

public ChargeRecord(
    RecurringExpense recurringExpense,
    DateOnly date,
    decimal amount,
    ChargeSource source,
    string? bankConcept = null,
    string? dedupKey = null,
    bool isDemo = false)
{
    EnsureIsValid(amount, bankConcept, dedupKey);

    RecurringExpense = recurringExpense;
    RecurringExpenseId = recurringExpense.Id;
    Date = date;
    Amount = amount;
    Source = source;
    BankConcept = bankConcept;
    DedupKey = dedupKey;
    IsDemo = isDemo;
    CreatedAt = DateTime.UtcNow;
}
```
Calcado de `PriceHistory`, no de `RecurringExpense`: **ninguna** propiedad tiene un método para cambiarla después de creada — no hay `Update`, ni `Change` de ningún tipo. Un cobro registrado es un hecho pasado ("el día X se cobraron Y euros"); si estuviera mal, lo correcto es borrarlo y crear uno nuevo, no mutarlo — misma filosofía que ya se explicó para `PriceHistory` ("un registro histórico no debería poder cambiarse una vez escrito, o deja de ser fiable como historial"), y coherente con la frase del apartado 4.4: "la app no inventa cobros pasados" — tampoco los **reescribe**.

El constructor recibe el `RecurringExpense` entero (no solo su id), mismo motivo que `PriceHistory(RecurringExpense recurringExpense, ...)`: puede sacar `RecurringExpenseId = recurringExpense.Id` él mismo, sin arriesgarse a que quien llama pase un id que no corresponda al objeto.

```csharp
private static void EnsureIsValid(decimal amount, string? bankConcept, string? dedupKey)
{
    if (amount <= 0)
    {
        throw new ArgumentOutOfRangeException("El importe del cobro debe ser mayor que cero.", innerException: null);
    }

    if (bankConcept is { Length: > 200 }) { /* ... */ }
    if (dedupKey is { Length: > 64 }) { /* ... */ }
}
```
`amount <= 0` (no solo `< 0`, como en el resto del proyecto): el apartado 4.4 exige `Amount > 0` — un cobro de 0 € no tiene sentido como hecho registrado, a diferencia de un `Amount` de `RecurringExpense`, donde 0 sí es válido (ej. un servicio gratuito temporalmente). `bankConcept is { Length: > 200 }` es el mismo patrón de propiedad ya visto en `DbUpdateExceptionExtensions` — comprueba a la vez que el string no es `null` y que supera la longitud, sin un `if` anidado.

`DedupKey` tiene, además, un índice único por `(RecurringExpenseId, DedupKey)`, tal cual pedía el apartado 4.4 — para evitar registrar dos veces el mismo cobro si se reimporta el mismo extracto bancario; vive en `ChargeRecordConfiguration.cs` (ver [Persistence.es.md](./Persistence.es.md)).

---

## `Domain/Entities/ImportProfile.cs`

Las columnas recordadas de un formato de extracto bancario ya visto (apartado 4.6) — con tabla real (`ImportProfileConfiguration`, ver [Persistence.es.md](./Persistence.es.md)), usada activamente por el importador de la Fase 4 (`ImportsController`, ver [Controllers.es.md](./Controllers.es.md) y [Import.es.md](./Import.es.md)).

```csharp
private static readonly Regex HeaderSignaturePattern = new(@"^[0-9a-f]{64}$");

private static readonly IReadOnlySet<string> ValidDateFormats = new HashSet<string>
{
    "dd/MM/yyyy", "dd-MM-yyyy", "dd.MM.yyyy", "dd/MM/yy", "yyyy-MM-dd", "yyyy/MM/dd"
};
```
`ValidDateFormats` no es un capricho: son, literalmente, los únicos formatos de fecha que el importador sabe reconocer (apartado 9.5) — si `DateFormat` pudiera llevar cualquier otra cosa, se estaría guardando un perfil que el propio importador no sabría aplicar después. `HeaderSignaturePattern` valida que la firma sea exactamente un hash SHA-256 en hexadecimal: 64 caracteres, solo `0-9a-f`. Esta firma no la escribe un usuario a mano — la calcula la propia app (apartado 9.4: minúsculas, sin tildes, celdas unidas con `|`, luego SHA-256) — así que exigirle el formato exacto es razonable: si no encaja, es un error de programación en quien llama, no una entrada legítima rara.

```csharp
public ImportProfile(
    string headerSignature,
    int dateColumn,
    int conceptColumn,
    int? amountColumn = null,
    int? debitColumn = null,
    int? creditColumn = null,
    int? signColumn = null,
    string? dateFormat = null,
    char? decimalSeparator = null)
{
    EnsureIsValid(/* ... */);

    // asigna todos los campos...
    CreatedAt = DateTime.UtcNow;
    LastUsedAt = CreatedAt;
}

public void MarkUsed() => LastUsedAt = DateTime.UtcNow;
```
`LastUsedAt` nace igual a `CreatedAt` (un perfil recién creado ya se ha "usado" una vez, para la asignación que lo generó) y `MarkUsed()` es el único método de la clase: se llamará cuando un fichero nuevo tenga la misma firma de cabecera y el perfil se aplique directamente (apartado 9.4, `usedSavedProfile: true`) — el resto de campos (las columnas) no cambian nunca después de creado; si el usuario corrige la asignación, lo lógico es que eso genere un `ImportProfile` **distinto** (firma distinta, al ser de un extracto distinto), no editar este.

```csharp
if ((debitColumn is null) != (creditColumn is null))
{
    throw new ArgumentException("Cargo y abono necesitan las dos columnas, o ninguna.");
}

var hasAmountColumn = amountColumn is not null;
var hasDebitAndCredit = debitColumn is not null && creditColumn is not null;

if (hasAmountColumn == hasDebitAndCredit)
{
    throw new ArgumentException(
        "Hace falta la columna de importe, o las de cargo y abono, pero no las dos a la vez ni ninguna.");
}
```
La regla del apartado 4.6 ("`AmountColumn`, o `DebitColumn` + `CreditColumn`") es una disyunción exclusiva: exactamente una de las dos formas, nunca ninguna, nunca las dos. `hasAmountColumn == hasDebitAndCredit` parece raro a primera vista, pero es la forma compacta de decir "ambas son iguales" — y las dos únicas formas en que dos booleanos son iguales son "las dos `true`" o "las dos `false`", que son exactamente los dos casos inválidos (las dos formas a la vez, o ninguna de las dos). Si fueran distintas (`true`/`false` en cualquier orden), es que se dio exactamente una — el caso válido.

---

## `Domain/Entities/AppSettings.cs`

La fila única de ajustes globales (apartado 4.7) — "única" en el sentido de que solo existirá una, insertada por la migración `ConvertToRecurringExpense` (ver [Persistence.es.md](./Persistence.es.md)), con endpoints reales en `GET`/`PUT /api/settings` (`SettingsController`, ver [Controllers.es.md](./Controllers.es.md)).

```csharp
private const int DefaultExtraPayMonths = (1 << 5) | (1 << 11); // June + December
```
`ActiveMonths`/`ExtraPayMonths` comparten la misma convención de máscara de bits (bit 0 = enero, ..., bit 11 = diciembre, apartado 4.3). `1 << 5` desplaza el bit `1` cinco posiciones a la izquierda — el bit correspondiente a junio (el sexto mes, índice 5 empezando en 0); `1 << 11` es diciembre. El operador `|` (OR a nivel de bit) los combina en una sola máscara con ambos bits encendidos — el valor por defecto de "pagas extra en junio y diciembre" del apartado 4.7.

```csharp
if (paymentsPerYear == 14 && BitOperations.PopCount((uint)extraPayMonths) != 2)
{
    throw new ArgumentOutOfRangeException("Con 14 pagas, las pagas extra deben marcar exactamente 2 meses.", innerException: null);
}
```
La regla "solo con 14 pagas" del apartado 4.7, literal: con 12 pagas, `ExtraPayMonths` no se valida en absoluto (su valor no se usa para nada con 12 pagas); con 14, tiene que marcar **exactamente** dos meses — ni uno, ni tres. Mismo `BitOperations.PopCount` que ya se usó en `RecurringExpense.ChargesPerYear` para contar meses activos.

El resto de la clase es idéntico en forma a `RecurringExpense`: constructor con valores por defecto, `EnsureIsValid` compartida entre el constructor y `UpdateSettings`, constructor privado para EF Core. Un detalle a propósito: `UpdateSettings` no recibe `isDemo` — activar o desactivar el modo demo es cosa de `EnableDemo`/`DisableDemo`, no de una edición normal de ajustes.

```csharp
public void EnableDemo()
{
    const int paydayDay = 28;
    const int paymentsPerYear = 14;

    EnsureIsValid(paydayDay, paymentsPerYear, DefaultExtraPayMonths, ReminderDaysBefore, ReminderHour);

    PaydayDay = paydayDay;
    PaymentsPerYear = paymentsPerYear;
    ExtraPayMonths = DefaultExtraPayMonths;
    IsDemo = true;
}

public void DisableDemo()
{
    PaydayDay = null;
    PaymentsPerYear = 12;
    ExtraPayMonths = DefaultExtraPayMonths;
    ReminderDaysBefore = 7;
    ReminderHour = 9;
    IsDemo = false;
}
```

Fase 7, mini-fase B (apartado 11.4). **`EnableDemo` fija la nómina (día 28, 14 pagas) y la pone a `true` — nada más.** El apartado 11.4 solo menciona esos tres campos ("Pone `AppSettings.IsDemo = true`, nómina el día 28 y 14 pagas") — `ReminderDaysBefore`/`ReminderHour` se quedan exactamente como estaban, nunca se tocan aquí.

**`DisableDemo` sí toca todos los campos, no solo los que `EnableDemo` cambió.** El apartado 11.4 pide "devuelve los ajustes a sus valores por defecto" sin matizar cuáles — una restauración completa a los mismos literales que ya usa el constructor por defecto (`null`, `12`, `DefaultExtraPayMonths`, `7`, `9`, `false`), para que desactivar la demo deje los ajustes exactamente como estarían en una instalación nueva, no a medio camino entre "los de la demo" y "los que hubiera antes de activarla" (el apartado no pide conservar lo que había antes).

**`EnableDemo` sigue llamando a `EnsureIsValid`, aunque sus valores son literales ya conocidos como válidos.** Es el mismo hábito defensivo que ya sigue cada mutador de esta clase (`UpdateSettings` también valida sus propios parámetros) — barato de mantener, y evita que una futura modificación de `EnsureIsValid` (una regla nueva, por ejemplo) se salte silenciosamente este único camino de código. `DisableDemo`, en cambio, no la llama: sus valores son los defaults de siempre, ya probados por los propios tests del constructor.

---

## `Domain/Entities/PriceHistory.cs`

```csharp
public class PriceHistory
{
    public int Id { get; private set; }

    public int RecurringExpenseId { get; private set; }
    public RecurringExpense RecurringExpense { get; private set; } = null!;

    public decimal OldPrice { get; private set; }
    public decimal NewPrice { get; private set; }
    public DateTime ChangedAt { get; private set; }

    public PriceHistory(RecurringExpense recurringExpense, decimal oldPrice, decimal newPrice)
        : this(recurringExpense, oldPrice, newPrice, DateTime.UtcNow)
    {
    }

    internal PriceHistory(RecurringExpense recurringExpense, decimal oldPrice, decimal newPrice, DateTime changedAt)
    {
        EnsureIsValid(oldPrice, newPrice);

        RecurringExpense = recurringExpense;
        RecurringExpenseId = recurringExpense.Id;
        OldPrice = oldPrice;
        NewPrice = newPrice;
        ChangedAt = changedAt;
    }

    private static void EnsureIsValid(decimal oldPrice, decimal newPrice)
    {
        if (oldPrice < 0)
        {
            throw new ArgumentOutOfRangeException("El precio anterior no puede ser negativo.", innerException: null);
        }

        if (newPrice < 0)
        {
            throw new ArgumentOutOfRangeException("El precio nuevo no puede ser negativo.", innerException: null);
        }

        if (newPrice == oldPrice)
        {
            throw new ArgumentOutOfRangeException("El precio nuevo no puede ser igual al anterior.", innerException: null);
        }
    }

    private PriceHistory()
    {
        // Required by EF Core.
    }
}
```
Una entidad deliberadamente **inmutable**: no tiene ningún método para modificarla después de creada (ni `Update`, ni setters públicos) — un registro histórico no debería poder cambiarse una vez escrito, o deja de ser fiable como historial. Su único constructor público (aparte del privado para EF Core) hace tres comprobaciones: ni el precio viejo ni el nuevo pueden ser negativos, y **no pueden ser iguales entre sí** — esta última es la que obliga a `RecurringExpense.ChangeAmount` a no poder "no hacer nada" en silencio: si alguien intenta cambiar el importe al mismo importe que ya tenía, aquí es donde explota con un `ArgumentOutOfRangeException`, que se traduce en un `400` para quien hizo la petición.

El segundo constructor (`internal`, visible solo dentro del ensamblado gracias a `InternalsVisibleTo` — ver `.csproj`) añade un cuarto parámetro, `changedAt`, para que los tests de `ExpensePriceInfoCalculator` (Fase 2, mini-fase D, apartado 5.6) puedan fijar una fecha exacta y comprobar la regla de "últimos 12 meses" sin depender del reloj real ni recurrir a trucos de reflexión. Nadie fuera del ensamblado puede usarlo — en producción, un `PriceHistory` siempre nace con `ChangedAt = DateTime.UtcNow`, tal cual antes.

Su clave foránea apuntó antes a `Subscription` (`SubscriptionId`); se movió a `RecurringExpenseId` en la Fase 1 (apartado 4.8, punto 7), junto con el resto del cambio de modelo.

# 🔬 Guía de Código — `Domain/`

[← Índice](./CodeGuide.es.md)

Las entidades de dominio son el único sitio del código con permiso para decidir si un dato es válido. Ninguna tiene setters públicos en sus propiedades (`private set` en todas) — la única forma de cambiar algo es a través de un método que, por dentro, aplica la regla correspondiente.

---

## `Domain/enum/BillingCycle.cs`

```csharp
public enum BillingCycle
{
    Day,
    Monthly,
    Yearly
}
```
Un enum normal de C#. Sin asignar valores explícitos, el compilador numera automáticamente desde `0`: `Day = 0`, `Monthly = 1`, `Yearly = 2`. Estos números son los que EF Core guarda en la columna `BillingCycle` de la tabla `Subscriptions` (ver [Database.es.md](../Database/Database.es.md#-referencia-de-enums)) — **no cambiar el orden** de los valores existentes sin pensar en la migración de datos, porque eso cambiaría el significado de los números ya guardados.

## `Domain/enum/SubscriptionStatus.cs`

```csharp
public enum SubscriptionStatus
{
    Active,
    Paused,
    Cancelled
}
```
Igual que el anterior: `Active = 0`, `Paused = 1`, `Cancelled = 2`.

---

## Enums nuevos de la Fase 1 (en curso)

Los seis enums de abajo (apartado 4.2 de la especificación) ya existen como ficheros en `Domain/enum/`, pero **todavía no los usa ninguna entidad ni el `DbContext`** — `BillingCycle` y `SubscriptionStatus`, de arriba, siguen siendo los que están realmente en juego hoy. Se documentan ya para no perder el porqué de cada uno; esta sección se fusionará con la de arriba en cuanto `RecurringExpense` sustituya a `Subscription`.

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

## `Domain/Entities/RecurringExpense.cs` (Fase 1, en curso)

La entidad nueva que sustituirá a `Subscription` (apartado 4.3 de la especificación). De momento **solo existe el fichero**: no la usa el `DbContext`, no tiene tabla, no hay controllers que la toquen — es el primer sub-paso de la Fase 1, solo los datos y las reglas de creación. Los métodos de comportamiento (cambiar el estado, cambiar el importe generando `PriceHistory`, actualizar detalles...) llegarán en un sub-paso posterior, igual que en `Subscription`.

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
25 propiedades en total, todas `private set` — mismo patrón que `Subscription`. Dos detalles nuevos respecto a esa:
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
    // ... 19 parámetros opcionales más, cada uno con el valor por defecto de la tabla 4.3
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
Copiado tal cual de `Subscription.ChangeStatus` (mismo rechazo del no-op, mismo truco del constructor de dos argumentos para que el mensaje quede en español puro) — solo cambia el tipo del parámetro, `ExpenseStatus` en vez de `SubscriptionStatus`.

```csharp
public void UpdateDetails(
    string name,
    ExpenseKind kind,
    string description,
    int intervalCount,
    IntervalUnit intervalUnit,
    // ... 15 parámetros más, uno por cada campo editable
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
Actualiza **todo salvo** `Status` (tiene su propio método, arriba) y la familia de campos de importe — `AmountMode`, `Amount`, `AmountMin`, `AmountMax` ni siquiera son parámetros de este método. Es la misma decisión que ya toma `Subscription.UpdateDetails` al no aceptar un `price`: cambiar el importe de un gasto `Fixed` tiene que generar un `PriceHistory` (apartado 4.5), así que se hace solo a través de un método dedicado — que todavía no existe, porque antes hay que migrar la clave foránea de `PriceHistory` de `Subscription` a `RecurringExpense` (apartado 4.8, no es trabajo de este sub-paso).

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
Dos **propiedades calculadas**: no guardan nada (no hay ningún campo de respaldo), se recalculan cada vez que se leen, a partir de los demás campos. Son la pieza que decide si un gasto es "incompleto" en el sentido del apartado 4.3 — y, a propósito, **no** son parte de `EnsureIsValid`: a un `RecurringExpense` le puede faltar `AnchorDate`, o el `Amount` en modo `Fixed`, y aun así se guarda sin problema — solo que no contará en ningún total, previsión ni calendario hasta que se completen. Es una distinción deliberada entre "inválido" (el constructor lo rechaza, nunca llega a existir) e "incompleto" (existe, se puede consultar y editar, pero la API lo marcará con `isIncomplete: true` cuando llegue el momento de construir esa respuesta — todavía no, en este sub-paso). `nameof(AnchorDate)` da el string `"AnchorDate"` sin escribirlo a mano — si la propiedad se renombrara algún día, esto se actualizaría solo, en vez de quedar un string suelto desincronizado.

Nótese que esto, tal cual, EF Core intentaría mapearlas como si fueran columnas de la tabla (una propiedad pública con captador es, por defecto, "parte del modelo" para EF Core) — habrá que decirle explícitamente que las ignore (`builder.Ignore(x => x.IsIncomplete)`, etc.) en `RecurringExpenseConfiguration`, cuando se cree en un sub-paso posterior.

```csharp
private static decimal ChargesPerYear(int intervalCount, IntervalUnit intervalUnit, int? activeMonths)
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
Implementa **solo la mitad** del apartado 5.3 (`chargesPerYear`), no el motor de cálculo completo de la Fase 2 (que todavía no existe) — la parte mínima necesaria para decidir el valor por defecto de `RemindBeforeCharge` en el constructor de arriba. `365m / intervalCount`: el sufijo `m` marca un literal `decimal` (en vez de `double`) — necesario porque `intervalCount` es `int` y, sin el sufijo, `365 / intervalCount` haría división de **enteros** (truncando el resultado) en vez de la división decimal que hace falta aquí. `BitOperations.PopCount((uint)activeMonths.Value)` cuenta cuántos bits a `1` tiene la máscara de meses activos — es decir, cuántos meses están marcados — sin tener que escribir un bucle a mano; dividir por `12m` da la fracción del año que esos meses representan (el ejemplo del IBI del apartado 5.3: 2 meses activos de 12 → cobros × 2/12).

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
El mismo constructor privado sin parámetros que ya tienen `Category`, `Subscription` y `PriceHistory`, por el mismo motivo: EF Core lo necesita para materializar instancias leyendo filas de la base de datos, sin pasar por `EnsureIsValid`. Todavía no se usa de verdad (no hay tabla), pero tiene que estar desde ya — si se añadiera después, cualquier entidad ya guardada antes de ese momento no se podría releer.

---

## `Domain/Entities/ChargeRecord.cs` (Fase 1, en curso)

El cobro real, individual, del apartado 4.4 — igual que `RecurringExpense`, de momento solo el fichero, sin tabla ni endpoints.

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

El constructor recibe el `RecurringExpense` entero (no solo su id), mismo motivo que `PriceHistory(Subscription subscription, ...)`: puede sacar `RecurringExpenseId = recurringExpense.Id` él mismo, sin arriesgarse a que quien llama pase un id que no corresponda al objeto.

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

`DedupKey` tiene, además, un índice único por `(RecurringExpenseId, DedupKey)` previsto en el apartado 4.4 — para evitar registrar dos veces el mismo cobro si se reimporta el mismo extracto bancario; ese índice se añadirá en la configuración de Fluent API, todavía no creada.

---

## `Domain/Entities/ImportProfile.cs` (Fase 1, en curso)

Las columnas recordadas de un formato de extracto bancario ya visto (apartado 4.6) — todavía sin tabla ni endpoints; la usará el importador de la Fase 4.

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

## `Domain/Entities/AppSettings.cs` (Fase 1, en curso)

La fila única de ajustes globales (apartado 4.7) — "única" en el sentido de que solo existirá una, insertada por la migración de la Fase 1; todavía no hay tabla ni endpoints.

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

El resto de la clase es idéntico en forma a `RecurringExpense`: constructor con valores por defecto, `EnsureIsValid` compartida entre el constructor y `UpdateSettings`, constructor privado para EF Core. Un detalle a propósito: `UpdateSettings` no recibe `isDemo` — activar o desactivar el modo demo es una funcionalidad propia de la Fase 7, que todavía no existe; añadirle ya un parámetro para algo que nada más puede llamar todavía sería construir por adelantado.

---

## `Domain/Entities/Category.cs`

```csharp
public class Category
{
    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
```
Tres propiedades, todas con `get` público pero `set` **privado**: se pueden leer desde cualquier sitio (`category.Name`), pero solo se pueden asignar desde dentro de la propia clase `Category`. `Name` se inicializa a `string.Empty` como valor por defecto (relevante para el constructor privado de abajo, que no le asigna nada).

```csharp
    public Category(string name)
    {
        EnsureIsValid(name);

        Name = name;
        CreatedAt = DateTime.UtcNow;
    }
```
El **constructor público**, la única forma de crear una `Category` válida desde el código de la aplicación. Primero valida (si `EnsureIsValid` lanza, el resto del constructor nunca se ejecuta — la categoría nunca llega a "existir" en un estado inválido), luego asigna. `DateTime.UtcNow` captura el instante exacto, en UTC (no la hora local del servidor) — convención usada en todo el proyecto para marcas de tiempo, para que no dependan de en qué zona horaria esté corriendo el proceso.

```csharp
    public void Rename(string name)
    {
        EnsureIsValid(name);
        Name = name;
    }
```
La única forma de cambiar el nombre después de creada. Misma validación que el constructor — si alguna vez se añadiera una regla nueva para "qué es un nombre válido", solo hay que tocarla en `EnsureIsValid`, y automáticamente se aplica tanto al crear como al renombrar.

```csharp
    private static void EnsureIsValid(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre no puede estar vacío.");
        }
    }
```
Método `private static` — no forma parte de la API pública de la clase, es un detalle interno de implementación compartido entre el constructor y `Rename`. `string.IsNullOrWhiteSpace(name)` es `true` si el string es `null`, `""`, o solo espacios en blanco. El mensaje de la excepción se escribe **a mano, en español** — a propósito, en vez de usar los helpers `ArgumentException.ThrowIfNullOrWhiteSpace(...)` de .NET: esos helpers son más cortos de escribir, pero generan el mensaje en inglés, y además el constructor de `ArgumentException` que acepta un `paramName` le añade automáticamente el sufijo `" (Parameter 'name')"` al final del mensaje — así que, para que el texto que acaba viendo quien llama a la API sea español puro, aquí se usa el constructor de un solo argumento (`new ArgumentException("mensaje")`, sin `paramName`), que no añade nada por su cuenta. Esta excepción es la que `ArgumentExceptionHandler` convierte en una respuesta `400` (ver [Infrastructure.es.md](./Infrastructure.es.md)).

```csharp
    private Category()
    {
        // Required by EF Core.
    }
}
```
Un **segundo constructor**, sin parámetros y **privado**. Nunca lo llama el código de la aplicación — existe exclusivamente porque EF Core, al leer una fila de la base de datos y reconstruir el objeto `Category` correspondiente, necesita poder crear una instancia vacía y luego rellenar sus propiedades por reflexión (sin pasar por el constructor público ni, por tanto, por `EnsureIsValid`). Que sea `private` impide que el código de la aplicación lo llame por error — solo EF Core, que tiene acceso especial a miembros privados para esto, puede usarlo.

---

## `Domain/Entities/Subscription.cs`

La entidad más rica del dominio. Repasando cada miembro:

```csharp
public class Subscription
{
    public int Id { get; private set; }

    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;

    public decimal Price { get; private set; }
    public BillingCycle BillingCycle { get; private set; }

    public DateTime StartDate { get; private set; }
    public DateTime? EndDate { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public SubscriptionStatus Status { get; private set; }

    public int CategoryId { get; private set; }
    public Category Category { get; private set; } = null!;
```
`EndDate` es `DateTime?` (anulable) — a diferencia de `StartDate`, puede no tener valor (una suscripción activa, sin fecha de fin todavía). `Category Category` es la **propiedad de navegación**: EF Core, cuando carga una suscripción con su categoría incluida, rellena este objeto entero, no solo `CategoryId`. El `= null!` es una promesa al compilador ("confía en mí, esto nunca será null cuando se use de verdad") — necesaria porque el proyecto tiene `<Nullable>enable</Nullable>` activado (el compilador avisaría de que una propiedad no anulable de tipo referencia debería inicializarse), pero en la práctica siempre se rellena, bien en el constructor público, bien por EF Core al cargar de la base de datos.

```csharp
    public Subscription(string name, string description, decimal price, BillingCycle billingCycle, DateTime startDate, Category category)
    {
        EnsureIsValid(name, price);

        Name = name;
        Description = description;
        Price = price;
        BillingCycle = billingCycle;
        StartDate = AsUtc(startDate);
        Category = category;
        CategoryId = category.Id;
        CreatedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
        Status = SubscriptionStatus.Active;
    }
```
El constructor recibe el objeto `Category` entero (no solo su id) — así puede sacar `category.Id` él mismo (`CategoryId = category.Id`), en vez de que quien llama tenga que pasar el id por duplicado y arriesgarse a que no coincida con el objeto. Toda suscripción nueva nace `Active` — no hay forma de crear una ya pausada o cancelada; tiene sentido, porque algo que acabas de dar de alta, por definición, está activo.

`AsUtc(startDate)` (definido al final de la clase, ver más abajo) es la segunda mitad del arreglo de la inconsistencia de fechas: `CreatedAt`/`UpdatedAt` siempre nacen de `DateTime.UtcNow` (ya `Kind = Utc`), pero `startDate` llega como parámetro desde fuera — en la práctica, desde `SubscriptionCreateRequest.StartDate`, deserializado por System.Text.Json a partir de un JSON como `"2026-11-21"`, sin zona. Cuando no hay ninguna pista de zona en el texto, System.Text.Json deja el `DateTime` resultante como `Kind = Unspecified`. Sin este `AsUtc`, la respuesta de `POST /api/Subscriptions` devolvía `startDate` **sin** `Z` justo al crear (el objeto en memoria todavía no había pasado por ningún `ValueConverter` de EF Core — eso solo pasa al **leer** de la base de datos, ver [Persistence.es.md](./Persistence.es.md#utcdatetimeconverterscs)), aunque sí lo llevara `createdAt`/`updatedAt` en la misma respuesta — una inconsistencia real, detectada repitiendo el flujo completo por HTTP.

```csharp
    public PriceHistory ChangePrice(decimal newPrice)
    {
        var priceHistory = new PriceHistory(this, Price, newPrice);

        Price = newPrice;
        UpdatedAt = DateTime.UtcNow;

        return priceHistory;
    }
```
La única forma de cambiar `Price`. Importante el orden: primero construye el `PriceHistory` (pasándole `this` — la propia suscripción —, el precio **viejo** que todavía está en `Price`, y el **nuevo**), y solo después actualiza `Price`. Si `new PriceHistory(...)` lanzara (por ejemplo, porque `newPrice` es igual al actual — ver más abajo), `Price` nunca llegaría a cambiar: la operación es "todo o nada". El método **devuelve** el `PriceHistory` creado — no lo guarda él mismo en la base de datos (esta clase no sabe nada de persistencia); es responsabilidad de quien llama (el controller) añadirlo al `DbContext` y guardar.

```csharp
    public void ChangeStatus(SubscriptionStatus newStatus)
    {
        if (newStatus == Status)
        {
            throw new ArgumentOutOfRangeException("El nuevo estado no puede ser igual al actual.", innerException: null);
        }

        Status = newStatus;
        UpdatedAt = DateTime.UtcNow;
    }
```
Rechaza explícitamente un cambio que no cambia nada (pasar de `Active` a `Active`). Esto no es un detalle cosmético: evita que alguien, por error, piense que "reactivar" algo que ya estaba activo tiene sentido como operación — si el estado no cambia, no hay nada que hacer, y el código lo deja claro lanzando en vez de aceptarlo en silencio.

El constructor usado aquí, `ArgumentOutOfRangeException(string? message, Exception? innerException)`, es el mismo truco que en `Category.EnsureIsValid`, pero adaptado a este tipo de excepción: la sobrecarga que acepta un `paramName` (la más habitual, `ThrowIfEqual` la usa por debajo) añadiría automáticamente `" (Parameter 'x')\nActual value was Y."` en inglés al mensaje — pasando `innerException: null` por esta otra sobrecarga, el mensaje queda exactamente como se escribió, en español puro.

```csharp
    public DateTime? GetNextRenewalDate(DateTime asOf)
    {
        if (Status != SubscriptionStatus.Active)
        {
            return null;
        }

        var today = asOf.Date;
        var start = StartDate.Date;

        var next = start >= today
            ? start
            : BillingCycle switch
            {
                BillingCycle.Day => today,
                BillingCycle.Monthly => NextMonthlyOccurrence(start, today, monthsPerCycle: 1),
                BillingCycle.Yearly => NextMonthlyOccurrence(start, today, monthsPerCycle: 12),
                _ => throw new ArgumentOutOfRangeException("Ciclo de facturación no soportado.", innerException: null)
            };

        if (EndDate is not null && next > EndDate.Value.Date)
        {
            return null;
        }

        return next;

        static DateTime NextMonthlyOccurrence(DateTime start, DateTime today, int monthsPerCycle)
        {
            var cyclesElapsed = (((today.Year - start.Year) * 12) + today.Month - start.Month) / monthsPerCycle;
            var next = start.AddMonths(cyclesElapsed * monthsPerCycle);

            return next < today ? start.AddMonths((cyclesElapsed + 1) * monthsPerCycle) : next;
        }
    }
```
El método más delicado de todo el backend — calcula, dada una fecha de referencia (`asOf`, normalmente "hoy"), cuándo cae la próxima renovación. Desglosado:

- **Guarda inicial**: si no está `Active`, no hay próxima renovación — `null`. Una suscripción pausada o cancelada nunca va a cobrarse.
- **`asOf.Date` / `StartDate.Date`**: `.Date` descarta la parte de hora, dejando solo año/mes/día a medianoche — así la comparación es por **día de calendario**, sin que una suscripción con hora `14:30:00` y una comparación hecha a las `09:00:00` den resultados raros.
- **Si la fecha de inicio todavía no ha llegado** (`start >= today`), la próxima renovación es, lógicamente, la propia fecha de inicio — todavía no se ha cobrado nunca.
- **Si ya empezó**, el cálculo depende del ciclo:
  - `Day` → simplemente `today`: una suscripción diaria siempre "se renueva hoy" (se cobra todos los días).
  - `Monthly` / `Yearly` → delegan en la función local `NextMonthlyOccurrence`, con `monthsPerCycle` 1 o 12 respectivamente (un año son 12 meses, así que "cada año" se trata como "cada 12 meses" — reutilizando la misma lógica).
- **El tope de `EndDate`**: si la próxima renovación calculada cae **después** de la fecha de fin, se devuelve `null` en su lugar — no tiene sentido anunciar un cobro que nunca va a llegar a pasar porque la suscripción ya habrá terminado.

**La función local `NextMonthlyOccurrence`** es donde está el bug que se corrigió antes en este proyecto (suscripciones que empiezan el día 31, o el 29 de febrero). La clave:
- `cyclesElapsed` calcula, con aritmética de enteros, **cuántos ciclos completos** han pasado entre `start` y `today`, contando en meses: `(today.Year - start.Year) * 12 + today.Month - start.Month` da la diferencia total en meses entre las dos fechas (ignorando el día), y dividir por `monthsPerCycle` da cuántos ciclos completos de ese tamaño han pasado. La división de enteros en C# **trunca** (descarta el resto), que es exactamente lo que se quiere: "cuántos ciclos completos ya han empezado".
- `start.AddMonths(cyclesElapsed * monthsPerCycle)` calcula la fecha de ese ciclo, **siempre a partir de la fecha original `start`**, nunca sumando mes a mes de forma iterativa sobre un resultado anterior. Esto es la corrección clave: `AddMonths` de .NET, cuando el mes de destino tiene menos días que el de origen (p. ej. ir de 31 de enero a febrero), recorta automáticamente al último día de ese mes (28 o 29 de febrero). Si en vez de recalcular siempre desde `start` se fuera sumando sobre el resultado anterior (31 ene → 28 feb → 28 mar, en vez de 31 ene → 28 feb → 31 mar), el recorte de un mes corto "contaminaría" todos los meses siguientes, y la suscripción se quedaría clavada en el día 28 para siempre en vez de volver al 31 en cuanto el mes lo permitiera. Calcular siempre `cyclesElapsed * monthsPerCycle` meses por delante de la fecha **original** evita ese arrastre.
- La última línea comprueba si el resultado quedó **antes** de `today` (puede pasar por cómo trunca la división de enteros cuando el día de inicio es mayor que el día de hoy dentro del mismo mes) y, si es así, suma un ciclo más.

```csharp
    public void UpdateDetails(string name, string description, BillingCycle billingCycle, DateTime startDate, DateTime? endDate, Category category)
    {
        EnsureIsValid(name, Price);

        Name = name;
        Description = description;
        BillingCycle = billingCycle;
        StartDate = AsUtc(startDate);
        EndDate = AsUtc(endDate);
        Category = category;
        CategoryId = category.Id;
        UpdatedAt = DateTime.UtcNow;
    }
```
Actualiza todo **salvo el precio** (nótese que `EnsureIsValid(name, Price)` usa el `Price` **actual**, el que ya tenía la entidad — no recibe uno nuevo como parámetro). Esto es intencional: cambiar el precio tiene una regla de negocio propia (dejar rastro en `PriceHistory`), así que se hace solo a través de `ChangePrice`, nunca aquí — de ahí que este método ni siquiera acepte un parámetro `price`. Mismo `AsUtc` que en el constructor, por el mismo motivo: `startDate`/`endDate` llegan aquí desde `SubscriptionUpdateRequest`, deserializados por System.Text.Json, y pueden venir con `Kind = Unspecified`.

```csharp
    private static void EnsureIsValid(string name, decimal price)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre no puede estar vacío.");
        }

        if (price < 0)
        {
            throw new ArgumentOutOfRangeException("El precio no puede ser negativo.", innerException: null);
        }
    }

    private Subscription()
    {
        // Required by EF Core.
    }

    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static DateTime? AsUtc(DateTime? value) =>
        value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null;
}
```
Mismo patrón que en `Category` (validación compartida, constructor privado sin parámetros solo para que EF Core pueda materializar instancias desde filas de la base de datos) y los mismos constructores "largos" de las excepciones, explicados arriba, para que el mensaje llegue en español puro al cliente de la API.

Los dos `AsUtc` son una **sobrecarga de método** (mismo nombre, distinta firma — una para `DateTime`, otra para `DateTime?`), para poder llamar a `AsUtc(startDate)` o `AsUtc(endDate)` sin tener que acordarse de cuál usar en cada sitio. `DateTime.SpecifyKind(value, DateTimeKind.Utc)` **no convierte nada** — no suma ni resta horas, solo cambia la etiqueta de qué tipo de hora es. Esto es correcto aquí porque, cuando el valor de entrada ya viene con zona (`"Z"` o un desplazamiento explícito en el JSON), System.Text.Json ya lo habría convertido a UTC él solo durante la deserialización — este método solo entra en juego, de hecho, cuando la fecha de entrada **no** traía ninguna pista de zona y quedó `Unspecified`; en ese caso, la convención de este proyecto es tratarla como UTC de todas formas.

---

## `Domain/Entities/PriceHistory.cs`

```csharp
public class PriceHistory
{
    public int Id { get; private set; }

    public int SubscriptionId { get; private set; }
    public Subscription Subscription { get; private set; } = null!;

    public decimal OldPrice { get; private set; }
    public decimal NewPrice { get; private set; }
    public DateTime ChangedAt { get; private set; }

    public PriceHistory(Subscription subscription, decimal oldPrice, decimal newPrice)
    {
        EnsureIsValid(oldPrice, newPrice);

        Subscription = subscription;
        SubscriptionId = subscription.Id;
        OldPrice = oldPrice;
        NewPrice = newPrice;
        ChangedAt = DateTime.UtcNow;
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
Una entidad deliberadamente **inmutable**: no tiene ningún método para modificarla después de creada (ni `Update`, ni setters públicos) — un registro histórico no debería poder cambiarse una vez escrito, o deja de ser fiable como historial. Su único constructor (aparte del privado para EF Core) hace tres comprobaciones: ni el precio viejo ni el nuevo pueden ser negativos, y **no pueden ser iguales entre sí** — esta última es la que obliga a `Subscription.ChangePrice` a no poder "no hacer nada" en silencio: si alguien intenta cambiar el precio al mismo precio que ya tenía, aquí es donde explota con un `ArgumentOutOfRangeException`, que se traduce en un `400` para quien hizo la petición.

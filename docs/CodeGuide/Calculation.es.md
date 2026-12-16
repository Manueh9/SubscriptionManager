# 🔬 Guía de Código — `Calculation/`

[← Índice](./CodeGuide.es.md)

El motor de cálculo del apartado 5 de la especificación — "un servicio sin dependencias de base de datos y con tests unitarios". Por eso vive en su propia carpeta, al margen de `Domain/` (entidades) e `Infrastructure/` (persistencia): son funciones **puras**, que no tocan el `DbContext` ni esperan nada inyectado por DI — reciben los datos que necesitan como parámetros, incluido "qué día es hoy" (nunca `DateTime.UtcNow`/`TimeProvider` internamente, para que sean triviales de testear con cualquier fecha) y, cuando hace falta, los `ChargeRecord` ya cargados (quien llama a estos métodos es responsable de traerlos de la base de datos antes).

De momento, los apartados 5.1 a 5.7 (fechas de cobro, importe estimado, coste anual/mensual, fecha límite de baja, eventos próximos, subida de precio y total pagado, resumen) — el resto del apartado 5 (previsión, nómina, hucha detallada) llega en la mini-fase H.

---

## `ChargeCycle.cs`

```csharp
public sealed record ChargeCycle(
    DateOnly PreviousChargeDate,
    DateOnly NextChargeDate,
    int DaysUntilNextCharge,
    int CycleDays,
    decimal CycleProgress);
```
El resultado de `ChargeCycleCalculator.Calculate` — los cinco campos que alimentan el "anillo de días" de la tarjeta de un gasto (apartado 5.1). Un `record` (apartado 0 de [ASPNET-WEBAPI.md] si quieres repasar qué es exactamente) porque es, igual que un DTO, puramente datos calculados — no tiene ningún comportamiento propio, ni falta que le hace.

## `OccurrenceMath.cs`

Toda la aritmética de "el cobro número `k` desde `AnchorDate`" — compartida entre `ChargeCycleCalculator` (este apartado) y `RecurringExpenseOccurrences` (más abajo), para no mantener dos copias de la misma fórmula. `internal`, no `public`: nadie fuera de `Calculation/` necesita llamarla directamente, solo a través de los calculadores que sí lo son.

### La idea de fondo: calcular siempre desde `AnchorDate`, nunca desde el cobro anterior

```csharp
public static DateOnly OccurrenceAt(DateOnly anchor, IntervalUnit unit, int count, int k) => unit switch
{
    IntervalUnit.Day => anchor.AddDays(k * count),
    IntervalUnit.Week => anchor.AddDays(k * count * 7),
    IntervalUnit.Month => anchor.AddMonths(k * count),
    IntervalUnit.Year => anchor.AddYears(k * count),
    _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unidad de intervalo no soportada.")
};
```
`k` es un entero **cualquiera**, positivo o negativo — el apartado 5.1 lo dice explícitamente: los cobros son `AnchorDate + k × intervalo`, para cualquier `k`. `OccurrenceAt` es la única función que "sabe" calcular una fecha de cobro, y siempre lo hace **desde `anchor`**, multiplicando `k` por el intervalo entero de una vez — nunca sumando el intervalo repetidamente sobre un resultado anterior. Esto es, literalmente, la misma corrección que ya se hizo una vez para `Subscription.GetNextRenewalDate` (ver [Domain.es.md] en su momento, o el `git log`): si en vez de esto se fuera sumando mes a mes sobre el resultado anterior, el recorte de un mes corto (31 enero → 28 febrero) se arrastraría a todos los meses siguientes, y la serie se quedaría clavada en el día 28 en vez de volver al 31 en cuanto el mes lo permitiera.

### Encontrar el `k` correcto sin recorrer la serie entero a entero

```csharp
public static int CeilingK(DateOnly anchor, IntervalUnit unit, int count, DateOnly from)
{
    var k = unit switch
    {
        IntervalUnit.Day => FloorDiv(from.DayNumber - anchor.DayNumber, count),
        IntervalUnit.Week => FloorDiv(from.DayNumber - anchor.DayNumber, count * 7),
        IntervalUnit.Month => FloorDiv(((from.Year - anchor.Year) * 12) + from.Month - anchor.Month, count),
        IntervalUnit.Year => FloorDiv(from.Year - anchor.Year, count),
        ...
    };

    while (OccurrenceAt(anchor, unit, count, k) < from) { k++; }
    while (OccurrenceAt(anchor, unit, count, k - 1) >= from) { k--; }

    return k;
}
```
Busca el **menor** `k` tal que `OccurrenceAt(k) ≥ from` — es decir, el propio `nextChargeDate` (cuando `from` es "hoy"), en forma de índice en vez de fecha. La división (`FloorDiv`, una división que redondea siempre hacia abajo, incluso con números negativos — a diferencia de la división entera normal de C#, que trunca hacia cero) da una **estimación rápida** de dónde está ese `k`, sin tener que probar `k=0,1,2,3...` uno a uno. Para `Day`/`Week` esa estimación es exacta (son intervalos de longitud fija, en días). Para `Month`/`Year` es solo aproximada — porque `AddMonths`/`AddYears` recortan en los meses cortos o en años no bisiestos, así que "cuántos meses hay entre dos fechas" no es lo mismo que "cuántos ciclos de `AddMonths` hay entre ellas" cuando el día de anclaje es un 29, 30 o 31.

Los dos `while` de después son la parte que **garantiza** el resultado exacto, sea cual sea el error de la estimación: el primero avanza `k` si la estimación se quedó corta; el segundo retrocede si se pasó. En la práctica, casi siempre hace 0 o 1 pasos — pero no hace falta demostrarlo matemáticamente para confiar en el resultado, porque el propio bucle se **autocorrige** hasta cumplir la condición exacta (`OccurrenceAt(k) ≥ from` y `OccurrenceAt(k-1) < from`), en vez de asumir que la estimación ya es perfecta.

`FirstActiveOccurrence` (la tercera función de este fichero, usada por `ChargeCycleCalculator` más abajo y también disponible para `RecurringExpenseOccurrences`) camina desde `startK` en la dirección que le digas (`step: 1` hacia el futuro, `step: -1` hacia el pasado), probando cada `k`, hasta encontrar uno cuyo mes tenga el bit correspondiente activo en la máscara de 12 bits (`activeMonths & (1 << (mes - 1))`). Siempre termina: `RecurringExpense` ya garantiza, en su propia validación (ver [Domain.es.md](./Domain.es.md)), que la máscara tiene como mínimo un mes marcado.

---

## `ChargeCycleCalculator.cs`

### El filtro de meses activos — solo para este par, nada más

```csharp
if (expense.ActiveMonths is { } activeMonths)
{
    next = FirstActiveOccurrence(anchor, unit, count, nextK, step: 1, activeMonths);
    previous = FirstActiveOccurrence(anchor, unit, count, nextK - 1, step: -1, activeMonths);
}
```
El apartado 5.1 dice, literalmente, que `nextChargeDate`/`previousChargeDate` "aplican **solo** el filtro de meses activos" — **no** `StartDate`, `EndDate` ni `TrialEndDate`, que sí se aplican en todos los demás usos de esta misma serie de cobros (apartados 5.3, 5.4, 5.5, 5.8...). Es una decisión deliberada de la especificación, pensada solo para el anillo visual de la tarjeta — no es un descuido de este código, así que no "arreglarlo" añadiendo esos otros filtros aquí.

### Las guardas del principio

```csharp
if (expense.Status != ExpenseStatus.Active || expense.IsIncomplete || expense.AnchorDate is null)
{
    return null;
}
```
El apartado 5.1 es explícito: los gastos `Paused`, `Cancelled` o incompletos "no tienen cobros previstos" — así que `Calculate` devuelve `null` entero, no un `ChargeCycle` con fechas sin sentido. `expense.AnchorDate is null` es, en la práctica, parte de lo que ya hace que `IsIncomplete` sea `true` (ver [Domain.es.md](./Domain.es.md)), pero se comprueba también aparte, explícitamente, porque el compilador necesita saber que `AnchorDate.Value` es seguro un poco más abajo — sin este `is null` por separado, haría falta un `!` en su lugar.

### `CycleProgress`, con el suelo del 0,04

```csharp
var cycleProgress = Math.Max(0.04m, 1m - ((decimal)daysUntilNextCharge / cycleDays));
```
Tal cual el apartado 5.1: `max(0,04; 1 − daysUntilNextCharge / cycleDays)`. El `(decimal)` delante de `daysUntilNextCharge` fuerza la división a hacerse en `decimal` en vez de como división entera (`int / int` en C# trunca el resultado a un entero, lo que aquí daría casi siempre `0` o `1`, nunca una fracción) — el mismo tipo de detalle que ya se vio al escribir `ChargesPerYear` en `RecurringExpense.cs`.

---

## `EstimatedCharge.cs` / `EstimatedChargeCalculator.cs` (apartado 5.2)

```csharp
public static EstimatedCharge Calculate(RecurringExpense expense, DateOnly date, IReadOnlyList<ChargeRecord> charges)
{
    var isEstimate = expense.AmountMode is AmountMode.Variable or AmountMode.Approximate;

    if (expense.PromoEndDate is { } promoEnd && date >= promoEnd && expense.PriceAfterPromo is { } priceAfterPromo)
    {
        return new EstimatedCharge(priceAfterPromo, isEstimate);
    }

    var amount = expense.AmountMode switch
    {
        AmountMode.Fixed => expense.Amount ?? 0m,
        AmountMode.Variable => AverageOfMostRecentCharges(charges) ?? expense.Amount ?? 0m,
        AmountMode.Approximate => ((expense.AmountMin ?? 0m) + (expense.AmountMax ?? 0m)) / 2m,
        _ => throw new ArgumentOutOfRangeException(...)
    };

    return new EstimatedCharge(amount, isEstimate);
}
```
`isEstimate` se calcula **antes** de mirar la promoción, y a propósito: el apartado 5.2 dice, en una frase aparte, que "el cobro se marca como estimado si el modo es `Variable` o `Approximate`" — sin ninguna excepción para cuando se aplica el precio tras la promoción. Así que un gasto `Approximate` cuya promoción ya terminó sigue devolviendo `isEstimate: true`, aunque en ese caso concreto el importe (`PriceAfterPromo`) sea, de hecho, un número exacto y conocido — la especificación no distingue ese matiz, y este código tampoco.

Dentro del `switch`, cada modo resuelve el importe a su manera: `Fixed` usa `Amount` directamente; `Approximate` la media de `AmountMin`/`AmountMax`; `Variable` delega en `AverageOfMostRecentCharges`. Los `?? 0m` no son una regla de negocio — son para los gastos **incompletos** (apartado 4.3), donde alguno de estos campos puede ser `null` legítimamente; este cálculo no rechaza un gasto incompleto, simplemente usa `0` donde falte el dato (quien llame a esto con un gasto incompleto para algo que de verdad importa, como el apartado 5.3, es responsable de decidir qué hacer con esa situación aparte — ver `ExpenseCostCalculator` más abajo).

```csharp
private static decimal? AverageOfMostRecentCharges(IReadOnlyList<ChargeRecord> charges)
{
    if (charges.Count == 0) { return null; }

    return charges
        .OrderByDescending(charge => charge.Date)
        .ThenByDescending(charge => charge.Id)
        .Take(3)
        .Average(charge => charge.Amount);
}
```
"La media de los 3 últimos `ChargeRecord`, o de los que haya si son menos" (apartado 5.2) — `Take(3)` después de ordenar por fecha descendente ya cubre las dos partes de esa frase: si hay menos de 3, `Take` simplemente da todos los que hay, sin lanzar ni rellenar con nada. `ThenByDescending(charge => charge.Id)` es solo para desempatar de forma determinista si dos cobros cayeran el mismo día (algo que puede pasar con cobros manuales) — sin esto, dos ejecuciones con los mismos datos podrían, en teoría, elegir un cobro distinto como "el más reciente de los empatados". Si no hay ningún cobro, devuelve `null` (no `0`) — para que `Calculate`, arriba, sepa distinguir "no hay cobros, usa `Amount` como estimación inicial" (apartado 5.2) de "la media dio igual a cero".

---

## `ExpenseCost.cs` / `ExpenseCostCalculator.cs` (apartado 5.3)

```csharp
public sealed record ExpenseCost(decimal ChargesPerYear, decimal CurrentChargeAmount, bool IsEstimate, decimal AnnualCost, decimal MonthlyEquivalent)
{
    public static readonly ExpenseCost Zero = new(0m, 0m, false, 0m, 0m);
}
```
`Zero` es una instancia **compartida y reutilizable** (`static readonly`, no una propiedad que construya una nueva cada vez) — como los `record` comparan por valor (ver `ASPNET-WEBAPI.md` si quieres repasar qué significa eso), cualquier comparación contra `ExpenseCost.Zero` funciona igual que comparar contra un `new ExpenseCost(0m, 0m, false, 0m, 0m)` recién creado, pero sin tener que escribir esos cinco ceros cada vez que hace falta "el coste de un gasto que no cuenta".

```csharp
public static ExpenseCost Calculate(RecurringExpense expense, DateOnly today, IReadOnlyList<ChargeRecord> charges)
{
    if (expense.Status != ExpenseStatus.Active || expense.IsIncomplete || IsInTrial(expense, today))
    {
        return ExpenseCost.Zero;
    }

    var chargesPerYear = RecurringExpense.ChargesPerYear(expense.IntervalCount, expense.IntervalUnit, expense.ActiveMonths);
    var currentCharge = EstimatedChargeCalculator.Calculate(expense, today, charges);
    var annualCost = currentCharge.Amount * chargesPerYear;

    return new ExpenseCost(chargesPerYear, currentCharge.Amount, currentCharge.IsEstimate, annualCost, annualCost / 12m);
}
```
Tres motivos de exclusión, los tres del apartado 5.3 ("cuentan 0... los gastos no activos, los incompletos y los que están en prueba gratuita"), y los tres devuelven exactamente el mismo `ExpenseCost.Zero` — nunca `null`: así, quien llame a este método (por ejemplo, el resumen del apartado 5.7, en una mini-fase posterior) no tiene que comprobar "¿es `null`?" aparte de "¿es cero?", porque son la misma cosa aquí a propósito.

`RecurringExpense.ChargesPerYear(...)` reutiliza la fórmula que ya existía dentro de la propia entidad (para el valor por defecto de `RemindBeforeCharge`, ver [Domain.es.md](./Domain.es.md)) — se cambió de `private` a `internal` ahí mismo para que `Calculation/` pudiera llamarla sin duplicar la fórmula en dos sitios que, con el tiempo, podrían acabar divergiendo.

`EstimatedChargeCalculator.Calculate(expense, today, charges)`: el "importe estimado de un cobro con fecha de hoy" que pide el apartado 5.3 es, literalmente, una llamada al cálculo del apartado 5.2 **con `today` como fecha del cobro** — de ahí que, si la promoción ya terminó, salga automáticamente `PriceAfterPromo` (apartado 5.2 ya lo resuelve), sin que `ExpenseCostCalculator` tenga que repetir esa comprobación por su cuenta.

```csharp
private static bool IsInTrial(RecurringExpense expense, DateOnly today) => expense.TrialEndDate is { } trialEnd && trialEnd > today;
```
Comparación **estricta** (`>`, no `>=`) — el apartado 5.3 lo dice así: "`TrialEndDate > hoy`". Un gasto cuya prueba termina **hoy mismo** ya cuenta de verdad (el cobro de hoy, si lo hay, ya no es gratuito).

---

## `RecurringExpenseOccurrences.cs` (el resto del apartado 5.1)

La mini-fase A solo necesitó el filtro de meses activos (el anillo de la tarjeta). Pero el apartado 5.1 describe, además, la serie **completa** de cobros futuros — la que de verdad representa "cuándo se cobra este gasto de verdad" — descartando los que caen en un mes desactivado, los anteriores a `StartDate`, los posteriores a `EndDate`, y los anteriores a `TrialEndDate` (uno que cae **justo** en `TrialEndDate` sí se cobra). Esa serie completa es la que necesitan 5.4 y 5.5 (y, más adelante, 5.6 y 5.8) — así que toca construirla ahora, en lugar de cuando mini-fase A la dejó aparcada.

```csharp
public static IEnumerable<DateOnly> FutureOccurrences(RecurringExpense expense, DateOnly from)
{
    if (expense.Status != ExpenseStatus.Active || expense.IsIncomplete || expense.AnchorDate is null)
    {
        yield break;
    }

    var anchor = expense.AnchorDate.Value;
    var unit = expense.IntervalUnit;
    var count = expense.IntervalCount;
    var k = OccurrenceMath.CeilingK(anchor, unit, count, from);

    while (true)
    {
        var date = OccurrenceMath.OccurrenceAt(anchor, unit, count, k);

        if (expense.EndDate is { } endDate && date > endDate) { yield break; }

        var monthActive = expense.ActiveMonths is not { } activeMonths || (activeMonths & (1 << (date.Month - 1))) != 0;
        var afterStart = expense.StartDate is not { } startDate || date >= startDate;
        var afterTrial = expense.TrialEndDate is not { } trialEnd || date >= trialEnd;

        if (monthActive && afterStart && afterTrial) { yield return date; }

        k++;
    }
}
```
`yield return`/`yield break` (un `IEnumerable<T>` que el compilador convierte en una máquina de estados, generando cada valor solo cuando quien llama realmente lo pide) en vez de devolver una `List<DateOnly>` ya construida, porque esta serie **no tiene un final natural** cuando el gasto no tiene `EndDate` — sería un gasto que se cobra para siempre. Quien llama decide cuántos quiere con `Take`/`TakeWhile`/`First` (`CancellationDeadlineCalculator` y `UpcomingEventCalculator`, más abajo, hacen justo eso).

`date > endDate` corta la serie por completo (`yield break`, no un simple "sáltate este") porque los cobros solo crecen según `k` crece — en cuanto uno se pasa de `EndDate`, todos los siguientes también se pasarían, así que no hay nada más que generar nunca. `StartDate`/`TrialEndDate`, en cambio, son filtros normales (se saltan el candidato y se sigue probando el siguiente `k`), porque antes de alcanzarlos puede haber candidatos que de verdad no cuentan, pero la serie sigue teniendo sentido después.

---

## `CancellationDeadline.cs` / `CancellationDeadlineCalculator.cs` (apartado 5.4)

```csharp
public static CancellationDeadline? Calculate(RecurringExpense expense, DateOnly today)
{
    if (expense.NoticeAmount is not { } noticeAmount || expense.NoticeUnit is not { } noticeUnit)
    {
        return null;
    }

    foreach (var renewalDate in RecurringExpenseOccurrences.FutureOccurrences(expense, today))
    {
        var deadline = Subtract(renewalDate, noticeAmount, noticeUnit);

        if (deadline >= today)
        {
            return new CancellationDeadline(deadline, deadline.DayNumber - today.DayNumber, renewalDate);
        }
    }

    return null;
}
```
"Fecha límite de baja" solo existe si el gasto tiene preaviso (`NoticeAmount` + `NoticeUnit`) — si no, `null` directamente, sin mirar nada más. Si lo tiene, recorre los cobros futuros **en orden** (gracias a que `FutureOccurrences` ya los genera así) y, para cada uno, calcula su límite (`cobro − preaviso`). El primero cuyo límite todavía no haya pasado (`≥ hoy`) es la respuesta — no necesariamente el límite del **próximo** cobro: si el preaviso de la próxima renovación ya venció, la fecha límite salta a la renovación siguiente. Es justo el ejemplo del propio apartado 5.4 (seguro anual, preaviso de 1 mes, renovación 15 de enero): visto desde el 20 de noviembre, el límite es el 15 de diciembre de la renovación de enero; visto desde el 20 de diciembre (ya pasado ese límite), la respuesta salta a la renovación del año siguiente.

Si el gasto está `Paused`/`Cancelled`/incompleto, `FutureOccurrences` ya no genera nada — el `foreach` nunca entra, y la función devuelve `null` sin necesidad de otra comprobación aparte.

```csharp
private static DateOnly Subtract(DateOnly date, int amount, NoticeUnit unit) => unit switch
{
    NoticeUnit.Day => date.AddDays(-amount),
    NoticeUnit.Week => date.AddDays(-amount * 7),
    NoticeUnit.Month => date.AddMonths(-amount),
    _ => throw new ArgumentOutOfRangeException(...)
};
```
Las tres unidades de preaviso que admite `NoticeUnit` (no hay `Year` — un preaviso de un año no tendría sentido práctico, y la validación de `RecurringExpense` ya limita `NoticeAmount` a 1-365).

---

## `UpcomingEvent.cs` / `UpcomingEventCalculator.cs` (apartado 5.5)

`UpcomingEvent` es un único `record` con un campo `Type` (`CancellationDeadline`/`PromoEnd`/`TrialEnd`/`CommitmentEnd`) y varios campos opcionales, en vez de cuatro `record` distintos — porque comparten lo esencial (`ExpenseId`, `ExpenseName`, `Kind`, `AccentColor`, `Type`, `Date`, `DaysLeft`) y solo difieren en 1-2 campos finales, cada uno `null` salvo para el `Type` al que pertenece.

```csharp
public static IReadOnlyList<UpcomingEvent> Calculate(RecurringExpense expense, DateOnly today, IReadOnlyList<ChargeRecord> charges)
{
    var horizon = today.AddDays(90);
    var events = new List<UpcomingEvent>();

    var deadline = CancellationDeadlineCalculator.Calculate(expense, today);
    if (deadline is not null && deadline.Date <= horizon) { events.Add(...); }

    if (expense.PromoEndDate is { } promoEnd && promoEnd >= today && promoEnd <= horizon) { events.Add(...); }
    if (expense.TrialEndDate is { } trialEnd && trialEnd >= today && trialEnd <= horizon) { events.Add(...); }
    if (expense.CommitmentEndDate is { } commitmentEnd && commitmentEnd >= today && commitmentEnd <= horizon) { events.Add(...); }

    return events.OrderBy(e => e.Date).ToList();
}
```
Cuatro bloques independientes, uno por tipo de evento, cada uno comprobando si su propia fecha cae dentro de la ventana `[hoy, hoy+90]` (apartado 5.5). El resultado se ordena por fecha antes de devolverlo — pero esto es solo el orden **dentro de los eventos de un gasto**; el resumen (apartado 5.7, mini-fase G) es quien junta los eventos de **todos** los gastos y los reordena de verdad por fecha y luego por nombre, como pide la especificación.

Dos detalles de cálculo, por tipo:
- **`PromoEnd`**: el "importe actual por cobro" se calcula con `EstimatedChargeCalculator.Calculate(expense, promoEnd.AddDays(-1), charges)` — un día **antes** de que acabe la promo, a propósito: si se pasara `promoEnd` tal cual, el propio `EstimatedChargeCalculator` ya aplicaría su regla de "promoción terminada" (apartado 5.2) y devolvería el precio **después** de la promo, justo lo contrario de lo que este evento quiere mostrar.
- **`TrialEnd`**: el "importe del primer cobro tras la prueba" es el primer elemento de `RecurringExpenseOccurrences.FutureOccurrences(expense, trialEnd)` — que, por el filtro de `TrialEndDate` ya explicado arriba, puede ser el propio `trialEnd` si ese día cae un cobro.

**Nota de diseño, por si hace falta revisarla más adelante**: la especificación no dice explícitamente si `PromoEnd`/`CommitmentEnd` deben desaparecer para un gasto `Paused`/`Cancelled`/incompleto — son fechas sueltas, no dependen de que haya cobros futuros. `CancellationDeadline` y `TrialEnd` sí quedan vacíos automáticamente en ese caso (dependen de `RecurringExpenseOccurrences`). Aquí se ha implementado tal cual dice la letra del apartado 5.5 (la fecha dispara el evento, sin mirar el estado) — puede que convenga añadir esa exclusión más adelante si al construir la API/el frontend (mini-fases E en adelante) resulta raro mostrar "tu promoción termina pronto" en un gasto que ya está pausado.

---

## `PriceChange.cs` / `PricePoint.cs` / `ExpensePriceInfo.cs` / `ExpensePriceInfoCalculator.cs` (apartado 5.6)

```csharp
public static ExpensePriceInfo Calculate(
    RecurringExpense expense, DateOnly today, IReadOnlyList<ChargeRecord> charges, IReadOnlyList<PriceHistory> priceHistory)
{
    var priceChange = expense.AmountMode == AmountMode.Fixed
        ? CalculatePriceChange(today, charges, priceHistory)
        : null;

    var totalPaid = charges.Sum(charge => charge.Amount);
    var series = BuildSeries(charges, priceHistory);

    return new ExpensePriceInfo(priceChange, totalPaid, series);
}
```
El apartado 5.6 dice "solo para gastos `Fixed`" refiriéndose exclusivamente al cálculo de `priceChange` — `totalPaid` y la serie del gráfico van aparte ("Además:"), así que se calculan siempre, sea cual sea el `AmountMode`. Por eso el `if` de `priceChange` está separado de las otras dos líneas, no envolviéndolas a todas.

### `priceChange`: cobros reales primero, `PriceHistory` como respaldo

```csharp
private static PriceChange? CalculatePriceChange(DateOnly today, IReadOnlyList<ChargeRecord> charges, IReadOnlyList<PriceHistory> priceHistory)
{
    if (charges.Count > 0)
    {
        var lastCharge = charges.OrderByDescending(charge => charge.Date).ThenByDescending(charge => charge.Id).First();
        var priorCutoff = lastCharge.Date.AddMonths(-11);
        var priorCharge = charges.Where(charge => charge.Date <= priorCutoff)
            .OrderByDescending(charge => charge.Date).ThenByDescending(charge => charge.Id).FirstOrDefault();

        if (priorCharge is not null)
        {
            return priorCharge.Amount == lastCharge.Amount || priorCharge.Amount == 0m
                ? null
                : new PriceChange(priorCharge.Amount, lastCharge.Amount, Round2(...), priorCharge.Date, lastCharge.Date);
        }
    }

    var cutoff = today.AddMonths(-12);
    var recentChange = priceHistory.Where(change => DateOnly.FromDateTime(change.ChangedAt) >= cutoff)
        .OrderByDescending(change => change.ChangedAt).FirstOrDefault();

    if (recentChange is null || recentChange.OldPrice == 0m) { return null; }

    var changedAt = DateOnly.FromDateTime(recentChange.ChangedAt);
    return new PriceChange(recentChange.OldPrice, recentChange.NewPrice, Round2(...), changedAt, changedAt);
}
```
Dos caminos, tal cual el apartado 5.6: **1)** si hay cobros, compara el último con "el cobro más reciente con fecha al menos 11 meses anterior" — anterior **al último cobro**, no a hoy, para poder comparar aunque el último cobro ya tenga semanas. Los 11 meses (no 12) dan un mes de margen por si la fecha de cobro real no cae clavada un año exacto antes. **2)** Si no hay esos dos cobros (ni siquiera uno, o solo cobros demasiado recientes entre sí), se usa el `PriceHistory` más reciente de los últimos 12 meses.

Un matiz que no está en la letra del apartado 5.6 pero sí hace falta en la práctica: si el camino 1 **sí** encuentra los dos cobros pero tienen el mismo importe, la función devuelve `null` directamente — no cae al `PriceHistory`. La especificación dice "sin dos cobros válidos: usa `PriceHistory`", y aquí sí había dos cobros válidos, solo que no mostraban ninguna subida; los cobros reales ya dieron una respuesta completa (no ha habido cambio), así que no hace falta mirar el historial además.

El `|| priorCharge.Amount == 0m` (y su equivalente con `recentChange.OldPrice == 0m`) es una guarda que la especificación no menciona: la fórmula de `percent` divide entre el importe de partida, y dividir un `decimal` entre cero lanza una excepción en tiempo de ejecución (a diferencia de `double`, que daría `Infinity`). Un `ChargeRecord.Amount` nunca puede ser `0` (su propio constructor lo rechaza — ver [Domain.es.md](./Domain.es.md)), pero un `PriceHistory.OldPrice` sí podría serlo en teoría (un gasto que empezó gratis y pasó a tener precio). Más que inventar una regla de negocio nueva, esto simplemente evita que ese caso límite tire la aplicación abajo — en la práctica no debería darse con datos reales.

### `Round2`: la excepción a "nunca redondear dentro del motor"

```csharp
private static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
```
El resto de `Calculation/` deja los resultados **sin redondear** y solo redondea la API al devolver importes (ver `ExpenseCostCalculator` más arriba). Aquí es distinto a propósito: el propio apartado 5.6 define `percent` como "`(to − from) / from × 100` **redondeado a 2 decimales**" — el redondeo no es un paso de presentación posterior, es parte de la fórmula del campo. Por eso se redondea aquí mismo, dentro del motor, y no se deja para más adelante.

### `totalPaid` y `priceHistorySeries`

```csharp
private static IReadOnlyList<PricePoint> BuildSeries(IReadOnlyList<ChargeRecord> charges, IReadOnlyList<PriceHistory> priceHistory)
{
    if (charges.Count > 0)
    {
        return charges.OrderBy(charge => charge.Date).ThenBy(charge => charge.Id)
            .Select(charge => new PricePoint(charge.Date, charge.Amount)).ToList();
    }

    return priceHistory.OrderBy(change => change.ChangedAt)
        .Select(change => new PricePoint(DateOnly.FromDateTime(change.ChangedAt), change.NewPrice)).ToList();
}
```
`totalPaid` es, literalmente, la suma de todos los `ChargeRecord` del gasto — sin exclusión alguna por `AmountMode` ni por estado. `priceHistorySeries` sigue la misma regla de respaldo que `priceChange`: si hay cobros reales, el gráfico se construye con ellos (fecha + importe, en orden cronológico); si no hay ninguno, se usa el `PriceHistory` en su lugar — un punto por cada cambio registrado, con su `NewPrice` y la fecha del cambio (`ChangedAt`), también en orden cronológico.

Para poder testear la regla de los 12 meses con una fecha exacta (en vez del reloj real), `PriceHistory` ganó un segundo constructor `internal` con un parámetro `changedAt` explícito — ver [Domain.es.md](./Domain.es.md). Nadie fuera del ensamblado puede usarlo; en producción, `ChangedAt` sigue siendo siempre `DateTime.UtcNow`.

---

## `ExpensesSummary.cs` / `ExpensesSummaryCalculator.cs` (apartado 5.7)

El resumen del panel principal, sobre **todos** los gastos a la vez — a diferencia del resto de `Calculation/`, que siempre opera sobre un único gasto. Como el resto de la carpeta, no redondea nada: eso es trabajo del controller (`ApiRounding`, ver [Controllers.es.md](./Controllers.es.md)).

```csharp
public static ExpensesSummary Calculate(IReadOnlyList<RecurringExpense> expenses, DateOnly today, ILookup<int, ChargeRecord> chargesByExpense)
```
Recibe la lista completa de gastos y un `ILookup<int, ChargeRecord>` (no un `Dictionary`) — el mismo tipo que ya construye `RecurringExpensesController.Get` con `.ToLookup(charge => charge.RecurringExpenseId)` (ver [Controllers.es.md](./Controllers.es.md)): indexar una clave que no existe en un `ILookup` da una secuencia vacía en vez de lanzar, así que `chargesByExpense[expense.Id]` siempre funciona, tenga o no cobros ese gasto en concreto.

### Un único recorrido, varias cosas a la vez
El método recorre la lista de gastos **una sola vez**, acumulando en el mismo bucle: los totales (`annualTotal`/`monthlyTotal`), los cuatro contadores, los datos de `next30Days`, la hucha, los grupos de `byKind` y los eventos de cada gasto — en vez de recorrer la lista 5 o 6 veces, una por cada cosa que hay que calcular. No es una optimización prematura: con los gastos de una app personal (decenas, no miles), daría igual en la práctica, pero escribirlo como un único bucle evita tener que decidir "¿qué gastos entran en este segundo recorrido?" cinco veces en vez de una.

### Las cuatro categorías son mutuamente excluyentes
```csharp
if (expense.Status != ExpenseStatus.Active) { inactiveCount++; continue; }
if (expense.IsIncomplete) { incompleteCount++; continue; }
if (expense.TrialEndDate is { } trialEnd && trialEnd > today) { trialCount++; continue; }

activeCount++;
// ... solo aquí se suma a annualTotal/monthlyTotal/byKind/monthlyToSetAside ...
```
El orden de estas comprobaciones importa: un gasto `Paused` e incompleto a la vez cuenta como `inactiveCount`, no como `incompleteCount` — su estado es el motivo más fuerte por el que no cuenta. Cada `continue` después de incrementar un contador garantiza que un gasto nunca se cuenta dos veces; solo los que llegan hasta `activeCount++` (activos, completos, sin prueba en curso) alimentan los totales, la hucha y `byKind` — exactamente la población que describe la frase que abre el apartado 5.7 ("sobre los gastos activos y completos que no están en prueba").

### La excepción deliberada: `next30Days` sí cuenta los gastos en prueba
```csharp
var isActiveAndComplete = expense.Status == ExpenseStatus.Active && !expense.IsIncomplete;

if (isActiveAndComplete)
{
    foreach (var date in RecurringExpenseOccurrences.FutureOccurrences(expense, today).TakeWhile(date => date <= horizon))
    {
        next30DaysTotal += EstimatedChargeCalculator.Calculate(expense, date, charges).Amount;
        next30DaysCount++;
    }
}
```
Esta comprobación es deliberadamente **más laxa** que la de los contadores de arriba — no excluye los gastos en prueba. El propio apartado 5.7 lo dice explícitamente ("sí incluye los cobros posteriores al fin de una prueba que caigan en la ventana"): un gasto que hoy todavía está en prueba, pero cuya prueba termina dentro de los próximos 30 días, puede tener un cobro real en esa ventana, y ese cobro sí debe aparecer en `next30Days.total`/`count` — aunque ese mismo gasto, a día de hoy, no cuente para `activeCount`/`annualTotal`. No hace falta ningún código especial para "saltarse" los cobros todavía dentro de la prueba: `RecurringExpenseOccurrences` ya los descarta por su cuenta (apartado 5.1, el filtro de `TrialEndDate`), así que lo único que queda dentro de la ventana es, precisamente, el primer cobro real tras la prueba, si cae a tiempo.

`TakeWhile(date => date <= horizon)` corta la serie (potencialmente infinita, si el gasto no tiene `EndDate`) en cuanto se pasa de `hoy + 30` — sin esto, `FutureOccurrences` seguiría generando fechas para siempre.

### La hucha
```csharp
if (cost.ChargesPerYear is > 0 and <= HuchaMaxChargesPerYear)
{
    monthlyToSetAside += cost.MonthlyEquivalent;
}
```
"Los gastos con `chargesPerYear ≤ 6`" (apartado 5.7) — el `> 0` no está en la letra de la especificación, pero tampoco cambia el resultado: esta comprobación solo se ejecuta ya dentro del grupo de gastos que "cuentan" (después de los tres `continue` de arriba), así que `ChargesPerYear` nunca sería `0` aquí de todas formas salvo que la fórmula de `RecurringExpense.ChargesPerYear` lo diera así por algún caso límite (improbable, pero no vale la pena arriesgarse a sumar un gasto con cero cobros al año "porque la condición `≤ 6` lo permitía").

### `byKind`: agrupar y ordenar dos veces
```csharp
var byKindSummaries = byKind
    .Select(entry => new KindSummary(
        entry.Key,
        kindTotals[entry.Key].Annual,
        kindTotals[entry.Key].Monthly,
        entry.Value.OrderByDescending(expense => expense.Annual).ToList()))
    .OrderByDescending(summary => summary.Annual)
    .ToList();
```
Dos niveles de orden descendente, los dos por `Annual` — el de fuera ordena los **tipos** (`ExpenseKind`) por su gasto anual total; el de dentro (`entry.Value.OrderByDescending(...)`) ordena los **gastos** dentro de cada tipo, también por su propio `Annual`. El apartado 5.7 solo dice "ordenados de mayor a menor" una vez, pero el ejemplo que da (el gráfico de dos anillos) solo tiene sentido si las dos listas —tipos y gastos dentro de cada tipo— siguen el mismo criterio.

### Los eventos: cada gasto aporta los suyos, el resumen los reordena todos juntos
```csharp
events.AddRange(UpcomingEventCalculator.Calculate(expense, today, charges));
// ...
var upcomingEvents = events.OrderBy(e => e.Date).ThenBy(e => e.ExpenseName).ToList();
```
`UpcomingEventCalculator` (apartado 5.5, mini-fase C) ya documentaba esto como pendiente: "combinar y reordenar entre todos los gastos es trabajo del resumen" — este es exactamente ese trabajo. Cada gasto aporta su propia lista (0 a 4 eventos, ya en orden dentro de sí misma), y el resumen las junta todas y las reordena **de verdad** por fecha y, a igualdad de fecha, por nombre del gasto — tal cual pide el apartado 5.5 ("ordenada por fecha y luego por nombre").

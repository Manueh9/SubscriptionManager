# 🔬 Guía de Código — `Calculation/`

[← Índice](./CodeGuide.es.md)

El motor de cálculo del apartado 5 de la especificación — "un servicio sin dependencias de base de datos y con tests unitarios". Por eso vive en su propia carpeta, al margen de `Domain/` (entidades) e `Infrastructure/` (persistencia): son funciones **puras**, que no tocan el `DbContext` ni esperan nada inyectado por DI — reciben los datos que necesitan como parámetros, incluido "qué día es hoy" (nunca `DateTime.UtcNow`/`TimeProvider` internamente, para que sean triviales de testear con cualquier fecha).

De momento, solo el apartado 5.1 (fechas de cobro) — el resto del apartado 5 llega en mini-fases posteriores de la Fase 2.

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

## `ChargeCycleCalculator.cs`

### La idea de fondo: calcular siempre desde `AnchorDate`, nunca desde el cobro anterior

```csharp
private static DateOnly OccurrenceAt(DateOnly anchor, IntervalUnit unit, int count, int k) => unit switch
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
private static int CeilingK(DateOnly anchor, IntervalUnit unit, int count, DateOnly today)
{
    var k = unit switch
    {
        IntervalUnit.Day => FloorDiv(today.DayNumber - anchor.DayNumber, count),
        IntervalUnit.Week => FloorDiv(today.DayNumber - anchor.DayNumber, count * 7),
        IntervalUnit.Month => FloorDiv(((today.Year - anchor.Year) * 12) + today.Month - anchor.Month, count),
        IntervalUnit.Year => FloorDiv(today.Year - anchor.Year, count),
        ...
    };

    while (OccurrenceAt(anchor, unit, count, k) < today) { k++; }
    while (OccurrenceAt(anchor, unit, count, k - 1) >= today) { k--; }

    return k;
}
```
Busca el **menor** `k` tal que `OccurrenceAt(k) ≥ hoy` — es decir, el propio `nextChargeDate`, en forma de índice en vez de fecha. La división (`FloorDiv`, una división que redondea siempre hacia abajo, incluso con números negativos — a diferencia de la división entera normal de C#, que trunca hacia cero) da una **estimación rápida** de dónde está ese `k`, sin tener que probar `k=0,1,2,3...` uno a uno. Para `Day`/`Week` esa estimación es exacta (son intervalos de longitud fija, en días). Para `Month`/`Year` es solo aproximada — porque `AddMonths`/`AddYears` recortan en los meses cortos o en años no bisiestos, así que "cuántos meses hay entre dos fechas" no es lo mismo que "cuántos ciclos de `AddMonths` hay entre ellas" cuando el día de anclaje es un 29, 30 o 31.

Los dos `while` de después son la parte que **garantiza** el resultado exacto, sea cual sea el error de la estimación: el primero avanza `k` si la estimación se quedó corta; el segundo retrocede si se pasó. En la práctica, casi siempre hace 0 o 1 pasos — pero no hace falta demostrarlo matemáticamente para confiar en el resultado, porque el propio bucle se **autocorrige** hasta cumplir la condición exacta (`OccurrenceAt(k) ≥ hoy` y `OccurrenceAt(k-1) < hoy`), en vez de asumir que la estimación ya es perfecta.

### El filtro de meses activos — solo para este par, nada más

```csharp
if (expense.ActiveMonths is { } activeMonths)
{
    next = FirstActiveOccurrence(anchor, unit, count, nextK, step: 1, activeMonths);
    previous = FirstActiveOccurrence(anchor, unit, count, nextK - 1, step: -1, activeMonths);
}
```
El apartado 5.1 dice, literalmente, que `nextChargeDate`/`previousChargeDate` "aplican **solo** el filtro de meses activos" — **no** `StartDate`, `EndDate` ni `TrialEndDate`, que sí se aplican en todos los demás usos de esta misma serie de cobros (apartados 5.3, 5.5, 5.8...). Es una decisión deliberada de la especificación, pensada solo para el anillo visual de la tarjeta — no es un descuido de este código, así que no "arreglarlo" añadiendo esos otros filtros aquí cuando se construyan las mini-fases siguientes.

`FirstActiveOccurrence` camina desde `startK` en la dirección que le digas (`step: 1` hacia el futuro, `step: -1` hacia el pasado), probando cada `k`, hasta encontrar uno cuyo mes tenga el bit correspondiente activo en la máscara de 12 bits (`activeMonths & (1 << (mes - 1))`). Siempre termina: `RecurringExpense` ya garantiza, en su propia validación (ver [Domain.es.md](./Domain.es.md)), que la máscara tiene como mínimo un mes marcado.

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

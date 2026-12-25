# 🔬 Guía de Código — `Backup/`

[← Índice](./CodeGuide.es.md)

La copia de seguridad en JSON propio (apartado 11.1) — Fase 6, troceada en 4 mini-fases: A (exportar), B (restaurar), C (motor de mapeo de Wallos), D (endpoints de Wallos). Esta página documenta la A; crece con cada mini-fase siguiente.

---

## `BackupDocument.cs` — mini-fase A

```csharp
public sealed record BackupDocument(
    string Format, int Version, DateTime ExportedAt,
    BackupSettings Settings, IReadOnlyList<BackupExpense> Expenses, IReadOnlyList<BackupImportProfile> ImportProfiles);

public sealed record BackupExpense(
    int Id, string Name, string Description, ExpenseKind Kind, ExpenseStatus Status,
    int IntervalCount, IntervalUnit IntervalUnit, DateOnly? AnchorDate, int? ActiveMonths, DateOnly? StartDate, DateOnly? EndDate,
    AmountMode AmountMode, decimal? Amount, decimal? AmountMin, decimal? AmountMax,
    DateOnly? CommitmentEndDate, decimal? EarlyCancellationFee, DateOnly? PromoEndDate, decimal? PriceAfterPromo, DateOnly? TrialEndDate,
    int? NoticeAmount, NoticeUnit? NoticeUnit, bool RemindBeforeCharge, bool RemindBeforeDeadline,
    string AccentColor, string Icon, string? CatalogId, DateTime CreatedAt, DateTime UpdatedAt,
    IReadOnlyList<BackupCharge> Charges, IReadOnlyList<BackupPriceHistory> PriceHistory);
```

**No reutiliza ningún DTO de respuesta ya existente (`RecurringExpenseResponse` y compañía) — a propósito.** Esos DTOs llevan encima los campos calculados de la Fase 2 (`nextChargeDate`, `cycleProgress`, `upcomingEvents`...), derivados de "hoy". Congelarlos dentro de una copia de seguridad sería un error: una copia restaurada un año después debe recalcularlos frescos contra el "hoy" de ese momento, no resucitar los que había cuando se exportó. `BackupExpense` lleva, en cambio, exactamente las columnas que `RecurringExpense` persiste de verdad — ni una más, ni una menos — igual que `BackupCharge`/`BackupPriceHistory`/`BackupSettings`/`BackupImportProfile` con sus respectivas entidades.

**`Id` se conserva, no se reasigna.** El apartado 11.1 dice "restaura una copia" — una restauración de verdad reconstruye la misma base de datos que había, no una nueva con otros ids. Conservar el `Id` original importa de verdad: el calendario `.ics` (apartado 11.3) construye sus `UID` como `{expenseId}-{tipo}-{fecha}@subscription-manager` — si una restauración renumerara los gastos, esos `UID` dejarían de ser estables para cualquier app de calendario que ya los tuviera guardados.

**`RecurringExpenseId` no aparece en `BackupCharge` ni en `BackupPriceHistory`.** Ambos ya viven anidados dentro de su `BackupExpense.Charges`/`PriceHistory` — repetir la clave foránea sería redundante, la propia posición en el documento ya la deja clara.

**`IsDemo` tampoco aparece en `BackupExpense` ni en `BackupCharge`.** Sería un campo siempre en `false`: ningún dato demo llega nunca a entrar en una copia de seguridad (ver `BackupBuilder` más abajo), así que no hay nada que el campo pudiera comunicar. `BackupSettings.IsDemo` sí se conserva — no es "datos demo", es un ajuste real sobre si el modo demo está activo, y restaurarlo junto con el resto de ajustes es lo correcto.

---

## `BackupBuilder.cs` — mini-fase A

```csharp
public static class BackupBuilder
{
    public const string Format = "subscription-manager-backup";
    public const int Version = 1;

    public static BackupDocument Build(
        AppSettings settings, IReadOnlyList<RecurringExpense> expenses,
        ILookup<int, ChargeRecord> chargesByExpense, ILookup<int, PriceHistory> priceHistoryByExpense,
        IReadOnlyList<ImportProfile> importProfiles, DateTime exportedAt)
    {
        var backupExpenses = expenses
            .Where(expense => !expense.IsDemo)
            .Select(expense => ToBackupExpense(expense, chargesByExpense[expense.Id], priceHistoryByExpense[expense.Id]))
            .ToList();

        return new BackupDocument(Format, Version, exportedAt, ToBackupSettings(settings), backupExpenses, importProfiles.Select(ToBackupImportProfile).ToList());
    }
}
```

Función pura, sin ningún acceso a la base de datos — igual que `Calculation/`/`Calendar/` antes: todo lo que necesita (ajustes, gastos, sus cobros e historial ya indexados, perfiles guardados) llega ya cargado desde quien la llama (`BackupController`, más abajo).

**"Excluye los datos `IsDemo`" se aplica en dos sitios, no uno solo.** El filtro principal (`expenses.Where(expense => !expense.IsDemo)`) ya basta en la práctica — un gasto demo nunca aporta cobros reales a un gasto que no lo sea — pero `ToBackupExpense` vuelve a filtrar `charges.Where(charge => !charge.IsDemo)` por su cuenta, como defensa ante el caso (hoy imposible, pero no imposible de verdad por diseño) de un cobro demo colgado de un gasto que no lo es. `PriceHistory` no necesita ese segundo filtro: no tiene su propio campo `IsDemo`, así que ya queda cubierto del todo por el filtro de gastos.

**El orden de las comprobaciones de `BackupBuilderTests` evita a propósito el problema de los ids en memoria.** Un `RecurringExpense`/`ChargeRecord` construido a mano en un test (sin pasar por una base de datos real) siempre tiene `Id == 0` — `ChargeRecord` fija su `RecurringExpenseId` leyendo `recurringExpense.Id` en el propio constructor (la misma trampa ya documentada en [Import.es.md](./Import.es.md) para la Fase 4). Dos gastos de prueba distintos compartirían entonces la misma clave `0` en cualquier `ILookup` que se construyera a partir de sus cobros. Los tests que necesitan cobros/historial de verdad usan siempre un único `RecurringExpense` (con varios cobros suyos, reales y demo) en vez de varios gastos a la vez — así el `Id` compartido de `0` sigue siendo, por construcción, la clave correcta para todos ellos.

---

## `BackupController.cs` — mini-fase A

```csharp
[ApiController]
[Route("api/backup")]
public class BackupController(SubscriptionManagerDbContext dbContext, TimeProvider timeProvider, IOptions<JsonOptions> jsonOptions) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult> Get()
    {
        var settings = await dbContext.AppSettings.AsNoTracking().FirstOrDefaultAsync() ?? new AppSettings();
        var expenses = await dbContext.RecurringExpenses.AsNoTracking().ToListAsync();
        // ... chargesByExpense, priceHistoryByExpense, importProfiles, igual que el resto de controllers ...

        var exportedAt = timeProvider.GetUtcNow().UtcDateTime;
        var document = BackupBuilder.Build(settings, expenses, chargesByExpense, priceHistoryByExpense, importProfiles, exportedAt);

        var json = JsonSerializer.SerializeToUtf8Bytes(document, jsonOptions.Value.JsonSerializerOptions);
        return File(json, "application/json; charset=utf-8", $"subscription-manager-{exportedAt:yyyy-MM-dd}.json");
    }
}
```

**`IOptions<Microsoft.AspNetCore.Mvc.JsonOptions>` inyectado, no un `JsonSerializerOptions` nuevo construido a mano.** `File(byte[], ...)` no pasa por el formateador de salida normal de ASP.NET Core (el que sí aplicaría automáticamente las convenciones JSON configuradas en `Program.cs`: propiedades en camelCase, enums como su nombre de miembro en vez de un número) — así que hay que serializar el documento a mano con `JsonSerializer.SerializeToUtf8Bytes`. Inyectar la instancia ya configurada (la misma que usa cualquier otro endpoint `Ok(...)`) garantiza que el backup usa exactamente las mismas convenciones, sin duplicar esa configuración ni arriesgarse a que diverjan con el tiempo.

**`exportedAt` se calcula una sola vez y se reutiliza dos veces**: como el campo `ExportedAt` del documento y como la fecha del nombre del fichero (`subscription-manager-2026-11-20.json`, apartado 11.1) — ambos deben ser, literalmente, el mismo instante, no dos lecturas distintas de "ahora" que podrían no coincidir si el reloj cambiara de día justo a mitad del método.

**Sin filtro de `Status` en la consulta de gastos**, igual que `SummaryController`/`CalendarController` — una copia de seguridad es, por definición, "todo", así que un gasto `Paused`/`Cancelled` tiene que aparecer en ella igual que uno `Active`. El único filtro real es el de `IsDemo`, y ese vive dentro de `BackupBuilder`, no aquí.

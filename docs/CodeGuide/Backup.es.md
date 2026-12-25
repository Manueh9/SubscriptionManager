# 🔬 Guía de Código — `Backup/`

[← Índice](./CodeGuide.es.md)

La copia de seguridad en JSON propio (apartado 11.1) — Fase 6, troceada en 4 mini-fases: A (exportar), B (restaurar), C (motor de mapeo de Wallos), D (endpoints de Wallos). Esta página documenta la A y la B; crece con cada mini-fase siguiente.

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

**`Id` viaja en el JSON, pero solo como referencia — restaurar (mini-fase B) no lo reutiliza.** Mantenerlo hace que el fichero sea legible/comparable contra la base de datos en vivo, pero una restauración le da a cada fila un id nuevo, igual que cualquier otra alta en esta app. Nada depende hoy de que un id sobreviva a una restauración — el calendario `.ics` se genera al vuelo, no es una suscripción persistente — así que no hay ninguna razón de corrección para pelear contra la generación de ids normal de EF Core.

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

---

## `BackupController.Restore` — mini-fase B

```csharp
[HttpPost("restore")]
public async Task<ActionResult> Restore(IFormFile file)
{
    // ... leer el fichero, deserializar a BackupDocument, validar Format/Version (400 si falla) ...

    await dbContext.Database.ExecuteSqlRawAsync("PRAGMA wal_checkpoint(FULL);");
    DatabaseMigrationService.BackUpNow(dbContext.Database.GetConnectionString()!, timeProvider);

    await using var transaction = await dbContext.Database.BeginTransactionAsync();

    await dbContext.ChargeRecords.ExecuteDeleteAsync();
    await dbContext.PriceHistories.ExecuteDeleteAsync();
    await dbContext.RecurringExpenses.ExecuteDeleteAsync();
    await dbContext.ImportProfiles.ExecuteDeleteAsync();
    await dbContext.AppSettings.ExecuteDeleteAsync();

    dbContext.AppSettings.Add(new AppSettings(/* ...desde document.Settings... */));

    foreach (var backupExpense in document.Expenses)
    {
        var expense = new RecurringExpense(/* ...todos los campos propios de backupExpense... */);
        if (backupExpense.Status != ExpenseStatus.Active) { expense.ChangeStatus(backupExpense.Status); }

        dbContext.RecurringExpenses.Add(expense);
        await dbContext.SaveChangesAsync(); // materializa expense.Id antes de que haga falta

        foreach (var charge in backupExpense.Charges)
        {
            dbContext.ChargeRecords.Add(new ChargeRecord(expense, charge.Date, charge.Amount, charge.Source, charge.BankConcept, charge.DedupKey));
        }

        foreach (var history in backupExpense.PriceHistory)
        {
            dbContext.PriceHistories.Add(new PriceHistory(expense, history.OldPrice, history.NewPrice, history.ChangedAt));
        }
    }

    foreach (var profile in document.ImportProfiles) { dbContext.ImportProfiles.Add(new ImportProfile(/* ... */)); }

    await dbContext.SaveChangesAsync();
    await transaction.CommitAsync();

    return NoContent();
}
```

Los cuatro pasos del apartado 11.1, en orden: **1)** valida `format`/`version`; **2)** copia el `.db` a `backups/`; **3)** borra todo y carga la copia dentro de una transacción; **4)** si algo falla, `await using var transaction` la deshace sola y la excepción llega al manejador global — nada se cambia.

**La validación va antes que cualquier otra cosa, a propósito.** Deserializar el JSON y comprobar `Format`/`Version` no toca la base de datos ni el disco en absoluto — un fichero corrupto o de otra versión se rechaza con un `400` sin haber hecho ninguna copia de seguridad ni tocado una sola fila. Solo una vez que el fichero es de verdad una copia reconocida se pasa a la parte que sí tiene efectos secundarios.

**`PRAGMA wal_checkpoint(FULL)` antes de copiar el `.db`, y no después.** SQLite en modo WAL (el que usa este proyecto) puede tener escrituras recientes todavía solo en el fichero `-wal`, no en el `.db` principal — una copia de fichero corriente y moliente, sin este paso antes, podría faltarle justo lo último que se guardó. El `PRAGMA` vuelca ese contenido pendiente al fichero principal antes de que `DatabaseMigrationService.BackUpNow` haga su copia, así que esa copia de seguridad es de verdad completa.

**`DatabaseMigrationService.BackUpNow` es el mismo método que ya usaba `ApplyPendingMigrations` al arrancar, ahora público y reutilizado.** Antes de esta mini-fase, copiar el `.db` a `backups/` y conservar solo las 10 copias más recientes solo pasaba antes de una migración pendiente, al arrancar la app. El apartado 11.1 pide exactamente la misma copia de seguridad antes de restaurar — así que, en vez de duplicar esa lógica, `ApplyPendingMigrations` se dividió para que ambos llamadores compartan el mismo método `BackUpNow(connectionString, timeProvider)`, sin cambiar su comportamiento (ver [Persistence.es.md](./Persistence.es.md)).

**`dbContext.Database.GetConnectionString()`, no una cadena de conexión inyectada aparte.** `Program.cs` nunca registra la cadena de conexión como su propio servicio en el contenedor de DI — solo existe como variable local, usada para configurar el `DbContext`. Pedírsela al propio `DbContext` ya configurado (`Database.GetConnectionString()`) evita tener que registrar nada nuevo solo para este único uso.

**`ExecuteDeleteAsync`, no `RemoveRange` + `SaveChangesAsync`.** Un borrado masivo de una tabla entera no necesita que EF Core cargue cada fila en memoria solo para marcarla como eliminada una por una — `ExecuteDeleteAsync` (EF Core 7+) genera un `DELETE` SQL directo contra cada tabla, sin ningún seguimiento de cambios de por medio. El orden (`ChargeRecords`, `PriceHistories`, `RecurringExpenses`, `ImportProfiles`, `AppSettings`) borra siempre los hijos antes que los padres, sin depender de que el borrado en cascada configurado en el modelo (ver [Persistence.es.md](./Persistence.es.md)) esté realmente activo a nivel de SQLite en ese momento.

**El constructor de `RecurringExpense` siempre pone `Status = Active`** — así que, si la copia dice `Paused`/`Cancelled`, hace falta una llamada aparte a `expense.ChangeStatus(...)` justo después de construirlo. `ChangeStatus` lanza una excepción si se le pide el mismo estado que ya tiene, por eso la llamada solo ocurre cuando `backupExpense.Status` es distinto de `Active` — pedirle "cambia a Active" a un gasto que ya nace Active sería, por definición, ese caso rechazado.

**`PriceHistory` se reconstruye con su constructor `internal` de cuatro argumentos, no el público de tres.** El público siempre pone `ChangedAt = DateTime.UtcNow`; el `internal` (añadido en la Fase 2 para que los tests pudieran fijar una fecha exacta al probar el corte de 12 meses del apartado 5.6) acepta la fecha tal cual. `ChangedAt` no es un dato de "metadatos" como `CreatedAt`/`UpdatedAt`/`LastUsedAt` (esos sí se dejan reiniciar a "ahora" sin ningún problema) — es el dato que `ExpensePriceInfoCalculator` usa de verdad para decidir qué cambios de precio caen dentro de los últimos 12 meses, así que restaurarlo mal rompería ese cálculo en silencio.

**`CreatedAt`/`UpdatedAt`/`LastUsedAt` no se restauran — nacen de nuevo, con la fecha de la restauración.** Es la simplificación que hace posible todo lo anterior: en vez de perseguir cada método mutador (`ChangeStatus`, `UpdateDetails`...) para que acepte también una marca de tiempo explícita, se acepta que estos campos son metadatos de administración, no datos que el usuario pueda ver o de los que dependa ningún cálculo — a diferencia de `PriceHistory.ChangedAt`, que si importa.

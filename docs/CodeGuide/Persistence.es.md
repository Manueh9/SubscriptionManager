# 🔬 Guía de Código — `Infrastructure/Persistence/` y `Migrations/`

[← Índice](./CodeGuide.es.md)

Todo lo relacionado con guardar y leer de SQLite.

---

## `SubscriptionManagerDbContext.cs`

```csharp
public class SubscriptionManagerDbContext(DbContextOptions<SubscriptionManagerDbContext> options) : DbContext(options)
{
    public DbSet<PriceHistory> PriceHistories => Set<PriceHistory>();

    public DbSet<RecurringExpense> RecurringExpenses => Set<RecurringExpense>();
    public DbSet<ChargeRecord> ChargeRecords => Set<ChargeRecord>();
    public DbSet<ImportProfile> ImportProfiles => Set<ImportProfile>();
    public DbSet<AppSettings> AppSettings => Set<AppSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SubscriptionManagerDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcNullableDateTimeConverter>();

        configurationBuilder.Properties<ExpenseKind>().HaveConversion<string>();
        configurationBuilder.Properties<ExpenseStatus>().HaveConversion<string>();
        configurationBuilder.Properties<IntervalUnit>().HaveConversion<string>();
        configurationBuilder.Properties<AmountMode>().HaveConversion<string>();
        configurationBuilder.Properties<NoticeUnit>().HaveConversion<string>();
        configurationBuilder.Properties<NoticeUnit?>().HaveConversion<string>();
        configurationBuilder.Properties<ChargeSource>().HaveConversion<string>();
    }
}
```

- `public class SubscriptionManagerDbContext(DbContextOptions<SubscriptionManagerDbContext> options) : DbContext(options)` — esto es un **constructor primario** (característica reciente de C#): el parámetro `options` declarado junto al nombre de la clase se convierte automáticamente en el constructor de la clase, y además queda disponible como variable capturada en todo el cuerpo de la clase. `: DbContext(options)` pasa ese mismo valor al constructor de la clase base (`DbContext`, de EF Core), que es quien realmente sabe qué hacer con él (contiene, entre otras cosas, la cadena de conexión fijada en `Program.cs` vía `UseSqlite`).
- `public DbSet<RecurringExpense> RecurringExpenses => Set<RecurringExpense>();` — una propiedad de solo lectura (cuerpo de expresión, `=>`) que, cada vez que se accede, llama a `Set<RecurringExpense>()` (heredado de `DbContext`). `Set<T>()` devuelve el `DbSet<T>` correspondiente a esa entidad — el punto de entrada para consultarla (`dbContext.RecurringExpenses.Where(...)`) o modificarla (`dbContext.RecurringExpenses.Add(...)`). Se usan las cinco igual, una por cada tabla.
- `OnModelCreating` es un método que EF Core llama **una vez**, la primera vez que necesita construir el modelo completo (qué tablas hay, qué columnas, qué relaciones) — no en cada petición. `modelBuilder.ApplyConfigurationsFromAssembly(...)` busca, por reflexión, **todas** las clases del ensamblado actual que implementen `IEntityTypeConfiguration<T>` (hoy, cinco, ver abajo) y las aplica automáticamente — así, añadir una entidad nueva con su configuración no obliga a tocar este fichero para "registrarla a mano".
- `ConfigureConventions` es distinto de `OnModelCreating`: en vez de configurar una entidad o columna concreta, configura una regla que se aplica **a cualquier propiedad de un tipo dado**, en todo el modelo, de forma automática. Se usa para dos cosas: que **toda** propiedad `DateTime` (y `DateTime?`) de cualquier entidad pase por `UtcDateTimeConverter`/`UtcNullableDateTimeConverter` (ver más abajo) al leerla de la base de datos; y que los seis enums de la Fase 1 (`ExpenseKind`, `ExpenseStatus`...) se guarden como **texto**, no como el número entero de su posición (apartado 4.2 de la especificación: `"Insurance"`, no `2`) — una línea por tipo de enum, porque `Properties<T>()` solo cubre el tipo exacto que le des (de ahí que `NoticeUnit` necesite también su variante anulable, `NoticeUnit?`, igual que ya pasaba con `DateTime`/`DateTime?`).

> **Nota histórica**: durante buena parte de la Fase 1, mientras las 4 entidades/`Configuration` nuevas ya estaban en el modelo pero todavía no existía la migración real, este fichero llevaba un `OnConfiguring` temporal que silenciaba `RelationalEventId.PendingModelChangesWarning` — el aviso que EF Core lanza al llamar a `Database.Migrate()` si el modelo en C# no coincide con lo que describen las migraciones existentes. Se quitó en cuanto se escribió la migración `ConvertToRecurringExpense` (ver más abajo), que es lo que de verdad hacía falta — confirmado con `dotnet ef migrations has-pending-model-changes`.

---

## `UtcDateTimeConverters.cs`

```csharp
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    convertToProviderExpression: v => v,
    convertFromProviderExpression: v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

public sealed class UtcNullableDateTimeConverter() : ValueConverter<DateTime?, DateTime?>(
    convertToProviderExpression: v => v,
    convertFromProviderExpression: v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
```

Arregla una inconsistencia real que se detectó probando el flujo completo por HTTP: en la misma respuesta de `PUT /api/Subscriptions/{id}/price`, `UpdatedAt` salía con `Z` al final (`"2026-11-21T08:19:48.380718Z"`) pero `CreatedAt` no (`"2026-11-21T08:19:48.305605"`), siendo los dos UTC de verdad. La causa: `UpdatedAt` se acababa de asignar en memoria con `DateTime.UtcNow` (que marca `Kind = Utc`, y System.Text.Json añade la `Z` cuando serializa eso), mientras que `CreatedAt` venía de releer la fila de SQLite — y SQLite no tiene ningún concepto de zona horaria, así que EF Core, al convertir el texto de vuelta a `DateTime`, siempre devuelve `Kind = Unspecified`, sin importar lo que se guardara.

Un `ValueConverter<TModel, TProvider>` de EF Core es, exactamente, un par de funciones: una para convertir el valor de C# a lo que se guarda (`convertToProviderExpression`), y otra para el camino inverso, al leer (`convertFromProviderExpression`). Aquí:
- Al escribir (`v => v`), no se toca nada — el valor se guarda tal cual, porque ya es UTC.
- Al leer (`v => DateTime.SpecifyKind(v, DateTimeKind.Utc)`), se fuerza el `Kind` a `Utc` — `DateTime.SpecifyKind` no convierte nada, solo cambia la etiqueta de qué tipo de hora es, sin tocar el número de ticks.

El segundo converter (`UtcNullableDateTimeConverter`) es necesario aparte porque el convenio de `ConfigureConventions` (en `SubscriptionManagerDbContext.cs`, ver arriba) distingue `DateTime` de `DateTime?` como dos tipos distintos — una propiedad anulable como `Subscription.EndDate` no quedaría cubierta por el converter no anulable. `v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v` simplemente deja pasar `null` tal cual, sin intentar llamar a `SpecifyKind` sobre un valor que no existe.

**Por qué esto no exige una migración nueva**: el converter no cambia qué tipo de columna usa SQLite (sigue siendo `TEXT`, igual que antes) — solo cambia cómo interpreta EF Core, en memoria, el valor que ya hay ahí. Confirmado con `dotnet ef migrations has-pending-model-changes`, que no detecta ningún cambio pendiente tras añadir esto.

---

## `Infrastructure/Persistence/Configurations/PriceHistoryConfiguration.cs`

```csharp
public class PriceHistoryConfiguration : IEntityTypeConfiguration<PriceHistory>
{
    public void Configure(EntityTypeBuilder<PriceHistory> builder)
    {
        builder.ToTable("PriceHistories");

        builder.HasKey(priceHistory => priceHistory.Id);

        builder.Property(priceHistory => priceHistory.OldPrice)
            .HasPrecision(10, 2);

        builder.Property(priceHistory => priceHistory.NewPrice)
            .HasPrecision(10, 2);

        builder.HasOne(priceHistory => priceHistory.RecurringExpense)
            .WithMany()
            .HasForeignKey(priceHistory => priceHistory.RecurringExpenseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
```
`OnDelete(DeleteBehavior.Cascade)`: un registro de historial de precios no significa nada sin el gasto al que pertenece, así que al borrar un `RecurringExpense`, sus registros de `PriceHistory` se borran automáticamente con él. La clave foránea apuntaba antes a `Subscription` (`SubscriptionId`); se movió a `RecurringExpenseId` en la Fase 1 (apartado 4.8, punto 7).

---

## Las 4 `Configuration` de las entidades nuevas de la Fase 1

Mismo patrón que `PriceHistoryConfiguration`, para las cuatro entidades nuevas del apartado 4.

### `RecurringExpenseConfiguration.cs`

```csharp
builder.Property(expense => expense.Name)
    .IsRequired()
    .HasMaxLength(100);
```
Sin `.UseCollation("NOCASE")` ni `HasIndex(...).IsUnique()` — a propósito: la especificación (apartado 4.3) decide explícitamente que `RecurringExpense.Name` **no** tiene ninguna restricción de unicidad (a diferencia de lo que tenían `Category`/`Subscription`, ya borrados).

```csharp
builder.Ignore(expense => expense.IsIncomplete);
builder.Ignore(expense => expense.MissingFields);
```
`Ignore(...)` le dice a EF Core "esta propiedad existe en la clase C#, pero no es parte del modelo — no le crees ninguna columna". Hace falta decírselo explícitamente porque, por defecto, EF Core intenta mapear **cualquier** propiedad pública con captador — y `IsIncomplete`/`MissingFields` (`Domain/Entities/RecurringExpense.cs`) son propiedades calculadas, sin ningún valor propio que guardar: se recalculan cada vez a partir de los demás campos.

El resto (precisión decimal en los cinco campos de importe, longitudes máximas) es idéntico en forma a `PriceHistoryConfiguration`.

### `ChargeRecordConfiguration.cs`

```csharp
builder.HasIndex(charge => new { charge.RecurringExpenseId, charge.DedupKey })
    .IsUnique();

builder.HasOne(charge => charge.RecurringExpense)
    .WithMany()
    .HasForeignKey(charge => charge.RecurringExpenseId)
    .OnDelete(DeleteBehavior.Cascade);
```
El índice único compuesto es el que pide el apartado 4.4, para no registrar dos veces el mismo cobro si se reimporta el mismo extracto bancario. Un matiz importante que no es obvio a simple vista: `DedupKey` es `string?` (solo los cobros importados lo llevan; los manuales no) — y SQLite, en un índice único, trata **cada `NULL` como distinto de cualquier otro `NULL`**. Eso es justo lo que se quiere aquí: dos cobros manuales del mismo gasto (los dos con `DedupKey = NULL`) **no** chocan entre sí por este índice; solo chocarían dos cobros **importados** con la misma clave de deduplicación. `OnDelete(DeleteBehavior.Cascade)` es la misma decisión que `PriceHistory` → `RecurringExpense`: un cobro no significa nada sin el gasto al que pertenece.

### `ImportProfileConfiguration.cs`

```csharp
builder.HasIndex(profile => profile.HeaderSignature)
    .IsUnique();
```
El índice único que hace posible, de verdad, "recordar" un perfil: cuando el importador calcula la firma de una cabecera nueva (apartado 9.4), puede preguntar "¿ya existe un `ImportProfile` con esta firma exacta?" apoyándose en este índice, en vez de recorrer toda la tabla a mano.

### `AppSettingsConfiguration.cs`

```csharp
public class AppSettingsConfiguration : IEntityTypeConfiguration<AppSettings>
{
    public void Configure(EntityTypeBuilder<AppSettings> builder)
    {
        builder.ToTable("AppSettings");

        builder.HasKey(settings => settings.Id);
    }
}
```
La más sencilla de las cuatro — solo tabla y clave primaria. Que esta tabla vaya a tener **siempre una única fila** (`Id = 1`, apartado 4.7) no se impone aquí a nivel de esquema (no hay ninguna restricción de base de datos que lo garantice) — es, sencillamente, una convención que respeta el propio código de la aplicación: nadie más que la migración semilla (apartado 4.8, `ConvertToRecurringExpense`, ver más abajo) inserta una fila en esta tabla.

---

## `Infrastructure/Persistence/DbUpdateExceptionExtensions.cs`

```csharp
public static class DbUpdateExceptionExtensions
{
    private const int SqliteConstraintViolation = 19; // SQLITE_CONSTRAINT

    public static bool IsConstraintViolation(this DbUpdateException exception) =>
        exception.InnerException is SqliteException { SqliteErrorCode: SqliteConstraintViolation };
}
```
- `public static bool IsConstraintViolation(this DbUpdateException exception)` — el `this` antes del parámetro convierte esto en un **método de extensión**: a partir de aquí, puede llamarse como si fuera un método de instancia de `DbUpdateException` (`algunaExcepcion.IsConstraintViolation()`), aunque `DbUpdateException` sea una clase de EF Core que este proyecto no puede modificar.
- `exception.InnerException is SqliteException { SqliteErrorCode: SqliteConstraintViolation }` — un **patrón de propiedad** de C#: comprueba a la vez que `InnerException` no es null, que es (o hereda de) `SqliteException`, **y** que su propiedad `SqliteErrorCode` vale exactamente `19`. Todo en una sola expresión, sin casts intermedios. El código `19` es el código de error oficial de SQLite para `SQLITE_CONSTRAINT` — "la operación viola una restricción" (clave única, clave foránea, etc.), documentado por el propio motor SQLite, no inventado por este proyecto.
- Por qué mirar `InnerException` y no la propia `DbUpdateException`: EF Core siempre envuelve el error real del proveedor de base de datos (aquí, SQLite) dentro de una `DbUpdateException` genérica — el código de error concreto vive en la excepción interna, no en la de EF Core.

## `Infrastructure/Persistence/SubscriptionManagerDbContextExtensions.cs`

```csharp
public static class SubscriptionManagerDbContextExtensions
{
    public static async Task<bool> TrySaveChangesAsync(this SubscriptionManagerDbContext dbContext)
    {
        try
        {
            await dbContext.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException exception) when (exception.IsConstraintViolation())
        {
            return false;
        }
    }
}
```
Otro método de extensión, esta vez sobre el propio `DbContext`. Lo interesante es el `catch`:

- `catch (DbUpdateException exception) when (exception.IsConstraintViolation())` — un **filtro de excepción** (`when`): el bloque `catch` solo se ejecuta si, además de ser una `DbUpdateException`, la condición del `when` es verdadera (reutilizando exactamente el mismo método de extensión de arriba). Si es una `DbUpdateException` pero **no** es una violación de restricción (p. ej. un bloqueo transitorio), este `catch` **no la atrapa** — se propaga hacia arriba, sin tocar, hasta llegar (si nadie más la atrapa) al middleware global, donde `DbUpdateExceptionHandler` tampoco la reclamará, acabando en un `500` genuino.
- `return false;` dentro del `catch` — en vez de relanzar o devolver algo especial, simplemente informa "no se pudo guardar por un conflicto" con un booleano sencillo, que el controller que llama puede comprobar con un `if`.

**Por qué existe, si ya está `DbUpdateExceptionHandler` para lo mismo**: este helper cubre una **carrera** (*race condition*) que el manejador global, por sí solo, no evita de forma elegante. Ejemplo: dos peticiones llegan casi a la vez para crear una categoría llamada `"Streaming"`. Las dos comprueban primero "¿existe ya este nombre?" (`dbContext.Categories.AnyAsync(...)`) y las dos ven que no, todavía, porque ninguna ha guardado aún. Las dos construyen la entidad y llaman a guardar. Solo una de las dos consigue escribir primero; la segunda choca contra el índice único de SQLite en el momento de `SaveChangesAsync()`, no antes. Sin `TrySaveChangesAsync`, esa segunda petición lanzaría una excepción sin control hasta el manejador global, que **sí** la convertiría en `409` igualmente — pero el controller, al no capturarla él mismo, no tendría ocasión de responder con el mensaje específico ("ya existe una categoría llamada...") en el mismo sitio que ya usa para el caso normal (cuando la comprobación previa detecta el duplicado a tiempo). Con `TrySaveChangesAsync`, el controller trata los dos caminos — "lo detecté yo antes de guardar" y "lo detectó la base de datos al guardar, por una carrera" — con el mismo bloque `if (!await dbContext.TrySaveChangesAsync()) return Conflict(...)`, en vez de tener dos formas distintas de llegar a la misma respuesta.

```csharp
public static Task<bool> IsDemoActiveAsync(this SubscriptionManagerDbContext dbContext) =>
    dbContext.AppSettings.AsNoTracking().Select(settings => settings.IsDemo).FirstOrDefaultAsync();
```

**Añadido en la Fase 7 (mini-fase C, apartado 11.4)**: "mientras dure la demo, todo lo que cree el usuario se marca también `IsDemo`" toca cuatro sitios distintos — `RecurringExpensesController` (`Create`, `RegisterCharge`), `ImportsController.Commit` y `WallosImportController.Commit` — y los cuatro necesitan exactamente la misma pregunta de un solo valor: "¿está la demo activa ahora mismo?". En vez de repetir la misma consulta `AppSettings.FirstOrDefaultAsync()` seguida de `?.IsDemo ?? false` cuatro veces, este método de extensión la deja en un único sitio, igual que `TrySaveChangesAsync` ya hacía para su propio patrón repetido.

**`Select(settings => settings.IsDemo).FirstOrDefaultAsync()`, no `FirstOrDefaultAsync()` seguido de `?.IsDemo`.** Proyectar el `bool` *antes* de materializar significa que EF Core genera un `SELECT IsDemo FROM AppSettings LIMIT 1` — nunca trae el resto de columnas de la fila para tirarlas. Y como `bool` es un tipo valor no anulable, `FirstOrDefaultAsync()` sobre una secuencia vacía (todavía no existe la fila de ajustes) devuelve su propio valor por defecto, `false` — exactamente la respuesta correcta ("no, no está en modo demo") sin necesitar ningún `?? false` aparte.

---

## `DatabaseConnectionStringProvider.cs`

```csharp
public static class DatabaseConnectionStringProvider
{
    public static string Resolve(string? configuredConnectionString)
    {
        if (!string.IsNullOrWhiteSpace(configuredConnectionString))
        {
            return configuredConnectionString;
        }

        var appDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SubscriptionManager");

        Directory.CreateDirectory(appDataDirectory);

        var databaseFilePath = Path.Combine(appDataDirectory, "data.db");

        return $"Data Source={databaseFilePath}";
    }
}
```
- `string? configuredConnectionString` — el `?` marca el parámetro como anulable: puede venir `null` (si la clave de configuración ni existe) o una cadena vacía (como está hoy en `appsettings.json`).
- `if (!string.IsNullOrWhiteSpace(configuredConnectionString)) return configuredConnectionString;` — si hay algo configurado de verdad (ni vacío ni solo espacios), se respeta tal cual, sin tocarlo — esto es lo que permite que alguien ponga su propia ruta en `appsettings.json` o por variable de entorno y quede garantizado que se usa esa, sin ninguna lógica de por medio.
- `Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)` — pide al sistema operativo la ruta "oficial" para datos de aplicación del usuario actual. .NET traduce esto a la convención de cada sistema: `C:\Users\{usuario}\AppData\Roaming` en Windows, `~/Library/Application Support` en macOS (confirmado en vivo durante este mismo sub-paso), o `~/.config` en Linux.
- `Path.Combine(...)` — construye la ruta uniendo fragmentos, usando el separador de carpetas correcto para el sistema operativo actual (`\` en Windows, `/` en macOS/Linux) — nunca concatenar rutas con `+` a mano, por eso.
- `Directory.CreateDirectory(appDataDirectory)` — crea la carpeta `SubscriptionManager` dentro de esa ruta si no existe todavía (no lanza error si ya existe — es seguro llamarlo siempre, incondicionalmente).
- `return $"Data Source={databaseFilePath}";` — una cadena de conexión de SQLite es, en su forma más simple, literalmente eso: la palabra clave `Data Source` seguida de la ruta del fichero `.db`.

---

## `DatabaseMigrationService.cs`

```csharp
public static class DatabaseMigrationService
{
    private const int MaxBackupsToKeep = 10;

    public static void ApplyPendingMigrations(
        SubscriptionManagerDbContext context,
        string connectionString,
        TimeProvider timeProvider)
    {
        if (!context.Database.GetPendingMigrations().Any())
        {
            return;
        }

        BackUpNow(connectionString, timeProvider);
        context.Database.Migrate();
    }

    public static void BackUpNow(string connectionString, TimeProvider timeProvider)
    {
        var databaseFilePath = new SqliteConnectionStringBuilder(connectionString).DataSource;

        if (File.Exists(databaseFilePath))
        {
            BackUp(databaseFilePath, timeProvider);
        }
    }
```
- `context.Database.GetPendingMigrations()` — le pregunta a EF Core: de todas las migraciones que existen en el código (`Migrations/*.cs`), ¿cuáles **no** están todavía registradas como aplicadas en la tabla interna `__EFMigrationsHistory` de esta base de datos concreta? Devuelve una lista de nombres; `.Any()` solo comprueba si hay al menos una.
- Si no hay ninguna pendiente, `return;` inmediato — no hay nada que hacer, ni copia de seguridad ni migración.
- `new SqliteConnectionStringBuilder(connectionString).DataSource` — en vez de intentar "adivinar" la ruta del fichero recortando el string a mano (`connectionString.Replace("Data Source=", "")`, frágil ante mayúsculas, espacios, u otros parámetros en la cadena), se usa la clase oficial de parseo de cadenas de conexión de SQLite, que entiende el formato completo y expone `.DataSource` ya separado.
- **`BackUpNow` es público desde la Fase 6 (mini-fase B), antes era el cuerpo privado de `ApplyPendingMigrations`.** `BackupController.Restore` (apartado 11.1) necesita exactamente la misma copia de seguridad — antes de restaurar, no antes de migrar — así que, en vez de duplicar "comprobar si el fichero existe, copiarlo, podar las antiguas", `ApplyPendingMigrations` se dividió para que ambos llamadores compartan este único método. Ningún comportamiento cambió para quien ya lo llamaba: `ApplyPendingMigrations` sigue haciendo exactamente lo mismo, en el mismo orden.
- `if (File.Exists(databaseFilePath))` — solo se hace copia de seguridad si el fichero **ya existe**. La primera vez que arranca la app (instalación nueva), no hay nada que respaldar — se migra directamente sobre una base de datos que todavía no tiene datos.
- `context.Database.Migrate()` — el método de EF Core que aplica, en orden, todas las migraciones pendientes (y ninguna más) a la base de datos real, creando además la tabla `__EFMigrationsHistory` si es la primera vez.

```csharp
    private static void BackUp(string databaseFilePath, TimeProvider timeProvider)
    {
        var backupDirectory = Path.Combine(Path.GetDirectoryName(databaseFilePath)!, "backups");
        Directory.CreateDirectory(backupDirectory);

        var baseName = Path.GetFileNameWithoutExtension(databaseFilePath);
        var extension = Path.GetExtension(databaseFilePath);
        var timestamp = timeProvider.GetUtcNow().ToString("yyyyMMddHHmmss");

        var backupFilePath = Path.Combine(backupDirectory, $"{baseName}-{timestamp}{extension}");
        File.Copy(databaseFilePath, backupFilePath, overwrite: true);

        PruneOldBackups(backupDirectory, baseName, extension);
    }
```
- `Path.GetDirectoryName(databaseFilePath)!` — obtiene la carpeta que contiene el fichero `.db` (todo menos el nombre del fichero); el `!` al final es un "confío en que esto no es null" para el compilador (no puede serlo en la práctica, porque `databaseFilePath` siempre viene de una ruta absoluta con carpeta).
- La carpeta de copias de seguridad se calcula como **hermana** del fichero real (`backups/` dentro de la misma carpeta que `data.db`) — así, si alguien configura una ruta de base de datos distinta a la de por defecto, las copias le siguen automáticamente, sin configuración aparte (la decisión que se tomó explícitamente contigo en este sub-paso).
- `Path.GetFileNameWithoutExtension` / `Path.GetExtension` — separan `"data.db"` en `"data"` y `".db"`, para poder reconstruir el nombre de la copia con el mismo patrón sea cual sea el nombre real del fichero (no asume que siempre se llama `"data"`).
- `timeProvider.GetUtcNow().ToString("yyyyMMddHHmmss")` — aquí es donde entra el `TimeProvider` inyectado: en vez de `DateTime.UtcNow` directo, se usa el que le hayan pasado como parámetro — en producción, el reloj real; en los tests, uno fijado a una fecha conocida, para poder comprobar el nombre exacto del fichero resultante. El formato `"yyyyMMddHHmmss"` da, por ejemplo, `20261121090000` — además de ser legible, al ser un número de ancho fijo, **ordenar alfabéticamente estos nombres de fichero equivale a ordenarlos cronológicamente**, lo cual se aprovecha más abajo.
- `File.Copy(databaseFilePath, backupFilePath, overwrite: true)` — copia byte a byte el fichero `.db` tal cual estaba, antes de tocarlo. `overwrite: true` evita un error si, por lo que sea, ya existiera un fichero con ese nombre exacto (en la práctica, solo pasaría si se hicieran dos copias en el mismo segundo).

```csharp
    private static void PruneOldBackups(string backupDirectory, string baseName, string extension)
    {
        var backupFiles = Directory.GetFiles(backupDirectory, $"{baseName}-*{extension}")
            .OrderByDescending(path => path, StringComparer.Ordinal)
            .Skip(MaxBackupsToKeep);

        foreach (var oldBackup in backupFiles)
        {
            File.Delete(oldBackup);
        }
    }
}
```
- `Directory.GetFiles(backupDirectory, $"{baseName}-*{extension}")` — lista solo los ficheros de esa carpeta que encajan con el patrón (p. ej. `"data-*.db"`), usando `*` como comodín — así no cuenta ningún otro fichero que, por lo que sea, hubiera en esa misma carpeta.
- `.OrderByDescending(path => path, StringComparer.Ordinal)` — los ordena como texto, de mayor a menor. Gracias a que la marca de tiempo tiene el formato de ancho fijo explicado arriba, ordenar como texto da exactamente el mismo resultado que ordenar por fecha real — del más reciente al más antiguo.
- `.Skip(MaxBackupsToKeep)` — se salta los primeros 10 (los más recientes, por el orden de arriba) y se queda con **el resto** — es decir, con los que hay que borrar.
- El `foreach` borra cada uno de esos. Resultado neto: nunca quedan más de 10 copias de seguridad, siempre las 10 más recientes.

---

## `Migrations/`

Tres ficheros por migración (`*.cs`, `*.Designer.cs`, y uno compartido `SubscriptionManagerDbContextModelSnapshot.cs`), todos **generados por `dotnet ef migrations add`** — no se editan a mano.

### `20261031181752_InitialCreate.cs`

El nombre del fichero empieza por una marca de tiempo (`20261031181752` = 31 de octubre de 2026, 18:17:52) seguida del nombre que se le dio al generarla — así quedan ordenadas cronológicamente solo por su nombre, igual que las copias de seguridad de arriba.

```csharp
protected override void Up(MigrationBuilder migrationBuilder)
{
    migrationBuilder.CreateTable(
        name: "Categories",
        columns: table => new
        {
            Id = table.Column<int>(type: "INTEGER", nullable: false)
                .Annotation("Sqlite:Autoincrement", true),
            Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
            CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
        },
        constraints: table =>
        {
            table.PrimaryKey("PK_Categories", x => x.Id);
        });
    // ... Subscriptions y PriceHistories, con la misma forma
```
Cada migración tiene dos métodos: `Up()` (qué hacer para **aplicar** el cambio) y `Down()` (cómo **deshacerlo**, por si hiciera falta volver atrás). `Up()` de esta primera migración crea las tres tablas desde cero, con sus columnas, tipos, claves primarias (`Autoincrement` para que SQLite asigne el `Id` solo) y las dos claves foráneas con `ReferentialAction.Restrict` / `.Cascade` que ya se explicaron en las configuraciones de arriba — EF Core traduce la Fluent API directamente a estas instrucciones concretas.

`Down()` simplemente borra las tres tablas, en el orden inverso al que se crearon (primero las que dependen de otras, por las claves foráneas).

### `20261121104359_AddNoCaseCollation.cs`

La segunda migración, que **modifica** una columna que ya existía en vez de crear algo nuevo:

```csharp
migrationBuilder.AlterColumn<string>(
    name: "Name",
    table: "Subscriptions",
    type: "TEXT",
    maxLength: 200,
    nullable: false,
    collation: "NOCASE",
    oldClrType: typeof(string),
    oldType: "TEXT",
    oldMaxLength: 200);
```
`AlterColumn` cambia una columna que ya existía — aquí, le añade la colación `NOCASE` que no tenía en la migración anterior. Los parámetros `old*` describen cómo era la columna **antes** del cambio — EF Core los necesita para poder generar correctamente el `Down()` (volver a como estaba) y, en otros motores de base de datos, para saber exactamente qué `ALTER` emitir; en SQLite en particular, cambiar la colación de una columna existente implica, por debajo, **recrear la tabla entera** (crear una nueva con la forma final, copiar los datos, borrar la vieja, renombrar) — algo que EF Core gestiona de forma transparente, pero que trae una advertencia real: SQLite necesita desactivar las claves foráneas (`PRAGMA foreign_keys = 0;`) mientras dura ese proceso, y ese `PRAGMA` en concreto **no puede ejecutarse dentro de una transacción**. Si la app se interrumpiera justo en ese momento, la migración quedaría a medio aplicar y habría que repararla a mano — por eso `DatabaseMigrationService` hace copia de seguridad del `.db` *antes* de intentar migrar nada (ver arriba), y por eso esta migración está **sola**, sin nada más mezclado: así, si algo fallara, el daño queda acotado a "esta colación en concreto", no a un lote más grande de cambios.

### `20261121104413_AddUniqueNameIndexes.cs`

La tercera migración, separada de la anterior a propósito (ver el aviso de arriba), crea los dos índices únicos que ya se vieron en las configuraciones — esta es la que los añadió por primera vez; antes de ella, los nombres no tenían ninguna restricción de unicidad:

```csharp
migrationBuilder.CreateIndex(
    name: "IX_Subscriptions_Name_CategoryId",
    table: "Subscriptions",
    columns: new[] { "Name", "CategoryId" },
    unique: true);

migrationBuilder.CreateIndex(
    name: "IX_Categories_Name",
    table: "Categories",
    column: "Name",
    unique: true);
```
`CreateIndex` sobre una tabla que ya existe, sin tocar ninguna columna, es una operación de SQLite normal y corriente — a diferencia de la migración anterior, esta sí se ejecuta entera dentro de una transacción, sin ningún aviso.

> **Nota histórica**: estas dos migraciones nacieron, en su momento, como una sola (`AddUniqueNameConstraints`), que mezclaba el `AlterColumn` de la colación con los dos `CreateIndex`. Se dividió en dos, siguiendo la recomendación textual del propio aviso de EF Core ("Create a separate migration that contains just this operation"), para que un fallo a mitad de la parte arriesgada (la colación) nunca pudiera arrastrar también a los índices. El esquema final — columnas, colación, índices — es exactamente el mismo de antes; solo cambió cómo se reparte entre ficheros de migración.

### `20261216032503_ConvertToRecurringExpense.cs`

La cuarta migración, la de la Fase 1 (apartado 4.8) — y la única de las cuatro **escrita a mano de principio a fin**, no generada por `dotnet ef migrations add` y aceptada tal cual. Al ejecutar ese comando, EF Core comparó el modelo anterior (`Subscription`/`Category`) contra el nuevo (`RecurringExpense`/`ChargeRecord`/`ImportProfile`/`AppSettings`) y, al no tener forma de saber que una cosa *sustituye* a la otra, propuso borrar las tablas viejas y crear las nuevas vacías — perdiendo todos los datos existentes. El `Up()` real sustituye eso por los 7 pasos que pide el apartado 4.8, en orden: renombrar tabla/columna, añadir columnas, convertir los datos, borrar lo que sobra de `Category`/`BillingCycle`, crear las tablas nuevas (+ la fila semilla de `AppSettings`), y renombrar la FK de `PriceHistory`.

```csharp
migrationBuilder.RenameTable(name: "Subscriptions", newName: "RecurringExpenses");
migrationBuilder.RenameColumn(name: "Price", table: "RecurringExpenses", newName: "Amount");
```
Los dos únicos renombrados "de verdad" (apartado 4.8, punto 2) — SQLite soporta `ALTER TABLE ... RENAME TO`/`RENAME COLUMN` de forma nativa, sin necesitar recrear la tabla. Importante: renombrar la tabla **actualiza solas** las claves foráneas de otras tablas que apuntaban a ella (la de `PriceHistories`, por ejemplo, pasa a apuntar a "RecurringExpenses" automáticamente, aunque conserve su nombre de restricción antiguo hasta que se renombre explícitamente más abajo).

```csharp
migrationBuilder.AddColumn<string>(name: "Kind", table: "RecurringExpenses", type: "TEXT", nullable: false, defaultValue: "Subscription");
// ... una línea por cada columna nueva de RecurringExpense
```
21 columnas nuevas (todo lo que `RecurringExpense` tiene y `Subscription` no). Las que son `NOT NULL` necesitan un `defaultValue` — SQLite exige un valor para rellenar las filas ya existentes al añadir una columna obligatoria — aunque ese valor por defecto se sobrescribe enseguida con el de verdad en el siguiente paso; son solo un valor "de aparcamiento" válido para que el `ALTER TABLE ADD` no falle.

```csharp
migrationBuilder.Sql("""
    UPDATE "RecurringExpenses"
    SET
        "Kind" = 'Subscription',
        "AmountMode" = 'Fixed',
        "IntervalCount" = 1,
        "IntervalUnit" = CASE "BillingCycle" WHEN 0 THEN 'Day' WHEN 1 THEN 'Month' WHEN 2 THEN 'Year' END,
        "AnchorDate" = date("StartDate"),
        "StartDate" = date("StartDate"),
        "EndDate" = date("EndDate"),
        "Status" = CASE "Status" WHEN 0 THEN 'Active' WHEN 1 THEN 'Paused' WHEN 2 THEN 'Cancelled' END,
        ...
    """);
```
El corazón de la migración (apartado 4.8, punto 4) — un `UPDATE` sobre los datos que **ya existen**, usando todavía `BillingCycle`/`CategoryId` (que se borran justo después). Dos detalles que no son obvios:
- `"Status"` ya existía en `Subscription` como `INTEGER` (0/1/2); en `RecurringExpense` es el mismo nombre de columna pero guardando **texto** (`ExpenseStatus` como string, apartado 4.2). SQLite no tiene problema en que un `UPDATE` cambie una columna de guardar números a guardar texto — es *type affinity*, no tipado estricto: no hace falta ningún `AlterColumn` para esto, solo cambiar el valor.
- `date("StartDate")` es una función de SQLite que entiende varios formatos de fecha/hora y siempre devuelve solo la parte de fecha (`'2026-01-15'`) — exactamente el formato en que EF Core guarda un `DateOnly`. Así, la misma columna `StartDate` pasa de guardar una fecha-hora completa (`Subscription.StartDate`, `DateTime`) a guardar solo la fecha (`RecurringExpense.StartDate`, `DateOnly`), sin necesitar tampoco ningún cambio de esquema — otra vez, solo cambia el valor, no el tipo de columna declarado.

```csharp
migrationBuilder.Sql("""
    UPDATE "RecurringExpenses"
    SET "Description" = "Description" ||
        CASE WHEN "Description" = '' THEN '' ELSE char(10) END ||
        'Categoría anterior: ' || (SELECT "Name" FROM "Categories" WHERE "Categories"."Id" = "RecurringExpenses"."CategoryId")
    WHERE EXISTS (SELECT 1 FROM "Categories" WHERE "Categories"."Id" = "RecurringExpenses"."CategoryId");
    """);
```
La única forma de no perder el nombre de la categoría, antes de que `Category` deje de existir como concepto: lo añade al final de `Description`, con un salto de línea delante solo si ya había algo escrito (`CASE WHEN "Description" = '' THEN '' ELSE char(10) END`). `||` es el operador de concatenación de SQLite (equivalente a `+` para strings en C#).

```csharp
migrationBuilder.DropIndex(name: "IX_Subscriptions_Name_CategoryId", table: "RecurringExpenses");
migrationBuilder.DropIndex(name: "IX_Subscriptions_CategoryId", table: "RecurringExpenses");
migrationBuilder.DropForeignKey(name: "FK_Subscriptions_Categories_CategoryId", table: "RecurringExpenses");
migrationBuilder.DropColumn(name: "BillingCycle", table: "RecurringExpenses");
migrationBuilder.DropColumn(name: "CategoryId", table: "RecurringExpenses");
```
`DropForeignKey` y `DropColumn`, en SQLite, **no se ejecutan en el sitio** — EF Core no tiene forma de hacer un `ALTER TABLE DROP CONSTRAINT`/`DROP COLUMN` directo para esto (son operaciones más nuevas que lo que el proveedor soporta de forma simple), así que los **difiere**: los acumula y los aplica todos juntos, al final de la migración entera, recreando la tabla (crear una copia con la forma final, copiar filas, borrar la vieja, renombrar) — sin que importe en qué línea de este fichero se hayan escrito. Esto tiene una consecuencia real y nada obvia, explicada en el siguiente bloque.

```csharp
migrationBuilder.Sql("COMMIT;");
migrationBuilder.Sql("PRAGMA foreign_keys = 0;");
migrationBuilder.Sql("DROP TABLE \"Categories\";");
migrationBuilder.Sql("PRAGMA foreign_keys = 1;");
migrationBuilder.Sql("BEGIN TRANSACTION;");
```
**El punto más delicado de toda la migración**, encontrado al escribir el test que la verifica de verdad (`ConvertToRecurringExpenseMigrationTests`), no solo razonando sobre el papel. Como se acaba de explicar, el `DropForeignKey`/`DropColumn` de arriba queda **pendiente** hasta el final de la migración — así que, en el momento en que se intenta `DROP TABLE "Categories"`, la clave foránea de `RecurringExpenses.CategoryId` hacia `Categories` **todavía existe físicamente**, aunque en el código C# el `DropForeignKey` aparezca escrito antes. SQLite, con las claves foráneas activadas (este proyecto las activa siempre, porque depende de que se cumplan para que `DbUpdateExceptionHandler`/`TrySaveChangesAsync` funcionen), rechaza borrar una tabla a la que todavía apunta una clave foránea viva, con el mismo error `FOREIGN KEY constraint failed` que se ve en una fila inválida. La solución es desactivar la comprobación justo para este paso — pero `PRAGMA foreign_keys` **no tiene efecto si se cambia dentro de una transacción** (esto ya se documentó para `AddNoCaseCollation`, arriba), así que primero hay que cerrar la transacción que EF Core abrió al principio de la migración (`COMMIT;`), cambiar el `PRAGMA` ya fuera de cualquier transacción, hacer el `DROP TABLE`, devolver el `PRAGMA` a su valor normal, y abrir una transacción nueva para que el resto de la migración (que EF Core sigue generando a continuación) tenga una transacción donde ejecutarse. Son 5 líneas de SQL puro, literal, escritas a mano — no hay ningún método de `MigrationBuilder` de más alto nivel para esto.

```csharp
migrationBuilder.Sql("""
    INSERT INTO "AppSettings" ("Id", "PaydayDay", "PaymentsPerYear", "ExtraPayMonths", "ReminderDaysBefore", "ReminderHour", "IsDemo")
    VALUES (1, NULL, 12, 2080, 7, 9, 0);
    """);
```
La fila semilla de `AppSettings` (apartado 4.8, punto 6) — los mismos valores por defecto que ya tiene el constructor de la entidad (`Domain/Entities/AppSettings.cs`), pero escritos aquí literalmente en SQL en vez de construir un objeto `AppSettings` (que, al ser una migración, no tiene acceso cómodo a la entidad tal cual la vería el resto de la app). `2080` es la máscara de bits de junio + diciembre (`(1 << 5) | (1 << 11)`), calculada a mano una vez en vez de en tiempo de ejecución.

El resto (renombrar la FK de `PriceHistory`, crear `ChargeRecord`/`ImportProfile`) usa los mismos `MigrationBuilder` ya vistos en `InitialCreate`, sin ninguna sorpresa nueva.

> **Nota sobre `Down()`**: a propósito, **no** deshace la conversión de datos — recrea `Subscriptions`/`Categories` vacías. Una vez aplicada esta migración, un `RecurringExpense` puede usar funcionalidades que no tienen ningún equivalente en el modelo viejo (`IntervalCount` > 1, varios meses activos, un `ChargeRecord`, un importe `Variable`/`Approximate`...) — no hay una forma correcta de "deshacer" eso de vuelta a una `Subscription`. Sirve para deshacer una actualización que todavía no se ha aplicado de verdad a ninguna base de datos con datos nuevos; no para recuperar una base de datos de producción que ya los tenga.

### `*.Designer.cs` y `SubscriptionManagerDbContextModelSnapshot.cs`

Los ficheros `*.Designer.cs` acompañan a cada migración y contienen metadatos que EF Core usa internamente (a qué `DbContext` pertenece la migración, el modelo completo en ese punto concreto del tiempo) — prácticamente nunca hace falta mirarlos.

`SubscriptionManagerDbContextModelSnapshot.cs` es distinto: hay **uno solo** para todo el proyecto (no uno por migración), y representa el modelo completo tal y como queda **después de aplicar todas las migraciones existentes hasta ahora**. Cuando se ejecuta `dotnet ef migrations add NombreNuevo`, EF Core compara el modelo actual de las clases C# (`Domain/Entities/` + `Configurations/`) contra esta foto, calcula la diferencia, la escribe como la migración nueva, y actualiza esta foto para que vuelva a reflejar el estado resultante. Por eso, al añadir una migración, **siempre** se actualizan dos cosas a la vez: el fichero de la migración nueva, y este snapshot.

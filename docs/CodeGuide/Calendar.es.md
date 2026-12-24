# 🔬 Guía de Código — `Calendar/`

[← Índice](./CodeGuide.es.md)

El generador de calendario `.ics` (apartado 11.3) — Fase 5, troceada en 4 mini-fases: A (formato RFC 5545 puro), B (constructores de eventos), C (ensamblado del documento), D (endpoints). Esta página documenta la A; crece con cada mini-fase siguiente.

---

## `IcsFormatting.cs` — mini-fase A

```csharp
public static class IcsFormatting
{
    private const int MaxOctetsPerLine = 75;

    public static string Escape(string text) => text
        .Replace("\\", "\\\\")
        .Replace(";", "\\;")
        .Replace(",", "\\,")
        .Replace("\r\n", "\\n")
        .Replace("\n", "\\n");

    public static string FoldLine(string line)
    {
        var bytes = Encoding.UTF8.GetBytes(line);
        if (bytes.Length <= MaxOctetsPerLine) { return line; }

        var segments = new List<string>();
        var position = 0;

        while (position < bytes.Length)
        {
            var budget = segments.Count == 0 ? MaxOctetsPerLine : MaxOctetsPerLine - 1;
            var length = Math.Min(budget, bytes.Length - position);

            while (length > 0 && position + length < bytes.Length && (bytes[position + length] & 0b1100_0000) == 0b1000_0000)
            {
                length--;
            }

            segments.Add(Encoding.UTF8.GetString(bytes, position, length));
            position += length;
        }

        return string.Join("\r\n ", segments);
    }
}
```

Las dos únicas reglas de formato de RFC 5545 que pide el apartado 11.3, sin saber nada todavía de eventos, gastos ni fechas — texto puro de principio a fin, como `Import/TextNormalization.cs` en la Fase 4.

**`Escape` escapa la barra invertida primero, antes que los otros tres.** Si escapara `;`, `,` o los saltos de línea antes, las barras invertidas que esas sustituciones introducen (`\;`, `\,`, `\n`) quedarían atrapadas por el paso de la barra invertida y se escaparían una segunda vez por error. Escapando `\` primero, cada uno de los otros tres pasos añade su propia barra invertida nueva sin que nada vuelva a tocarla.

**`\r\n` se pliega a un solo `\n` escapado, no a dos escapes seguidos.** El `Replace("\r\n", ...)` va antes que el `Replace("\n", ...)` a propósito: si fuera al revés, el `\n` de un salto `\r\n` ya se habría escapado suelto, y el `\r` sobrante se quedaría sin tratar en el texto final (RFC 5545 no reconoce un `\r` escapado por su cuenta).

**Por qué esto hace falta de verdad, y no es solo teoría.** El nombre de un gasto es texto libre del usuario — nada impide que alguien llame a un gasto "Movistar, fibra" o "Luz (pot. 2;3 kW)". Sin este escapado, esos caracteres romperían la sintaxis de línea de contenido de cualquier propiedad ICS (`SUMMARY`, `DESCRIPTION`...) que los incluyera tal cual.

**`FoldLine` mide en octetos UTF-8, no en caracteres de `string.Length`.** Un `SUMMARY` con "Netflix · 14,99 €" tiene menos caracteres .NET que octetos UTF-8 reales (`·` y `€` ocupan más de un byte cada uno) — medir con `string.Length` plegaría demasiado tarde y produciría líneas de más de 75 octetos de verdad. Por eso el método trabaja siempre sobre `Encoding.UTF8.GetBytes(line)`, nunca sobre el `string` directamente.

**El retroceso byte a byte evita partir un carácter multibyte por la mitad.** Un corte ciego a los 75 octetos exactos podría caer en mitad de los bytes de continuación de un carácter UTF-8 (los que empiezan por `10` en binario — `0b1000_0000` tras el `&` con la máscara `0b1100_0000`). El bucle `while` retrocede un byte cada vez que el siguiente byte sería uno de esos, hasta aterrizar justo en el límite de un carácter completo.

**Las líneas de continuación solo tienen 74 octetos de presupuesto, no 75.** RFC 5545 exige que cada línea de continuación empiece con un único espacio — ese espacio ocupa el primer octeto de esa línea, así que al contenido real solo le quedan 75 − 1 = 74 octetos antes de que haga falta otro pliegue.

**`FoldLine` no añade el CRLF final de cada línea física.** Devuelve los fragmentos ya unidos por `"\r\n "` (el salto más el espacio de continuación), pero sin un último `\r\n` al final — ese terminador es una propiedad de cómo se unen varias líneas de contenido dentro de un documento entero, no de cómo se pliega una sola línea; lo añadirá quien ensamble el documento completo (mini-fase C).

**Una línea que ya cabe en 75 octetos se devuelve exactamente igual, no con un pliegue de un solo segmento.** Así `FoldLine` es un *no-op* real para el caso común (la inmensa mayoría de `SUMMARY`/`DESCRIPTION` del calendario caben de sobra), y solo entra en juego de verdad para las líneas largas.

---

## `IcsEventBuilder.cs` — mini-fase B

```csharp
public static class IcsEventBuilder
{
    public static IReadOnlyList<string> BuildCharge(RecurringExpense expense, DateOnly chargeDate, EstimatedCharge charge, int reminderDaysBefore, int reminderHour, DateTimeOffset generatedAt)
    {
        var amountText = (charge.IsEstimate ? "≈" : "") + FormatAmount(charge.Amount);
        var summary = $"Cobro: {expense.Name} · {amountText}";

        return BuildEvent(uid: $"{expense.Id}-charge-{chargeDate:yyyyMMdd}", date: chargeDate, summary: summary,
            description: null, hasAlarm: expense.RemindBeforeCharge, reminderDaysBefore, reminderHour, generatedAt);
    }

    public static IReadOnlyList<string> BuildUpcomingEvent(UpcomingEvent upcomingEvent, bool remindBeforeDeadline, int reminderDaysBefore, int reminderHour, DateTimeOffset generatedAt)
    {
        var (slug, summary, description) = upcomingEvent.Type switch
        {
            UpcomingEventType.CancellationDeadline => ("deadline", $"Fecha límite de baja: {upcomingEvent.ExpenseName}",
                $"Si no quieres renovar, avisa antes de esta fecha. Renovación: {upcomingEvent.RenewalDate:dd/MM/yyyy}."),
            UpcomingEventType.PromoEnd => ("promo-end", $"Fin de la promoción: {upcomingEvent.ExpenseName}", (string?)null),
            UpcomingEventType.TrialEnd => ("trial-end", $"Fin de la prueba gratuita: {upcomingEvent.ExpenseName}", (string?)null),
            UpcomingEventType.CommitmentEnd => ("commitment-end", $"Fin de la permanencia: {upcomingEvent.ExpenseName}", (string?)null),
            _ => throw new ArgumentOutOfRangeException(...)
        };

        return BuildEvent(uid: $"{upcomingEvent.ExpenseId}-{slug}-{upcomingEvent.Date:yyyyMMdd}", date: upcomingEvent.Date,
            summary: summary, description: description, hasAlarm: remindBeforeDeadline, reminderDaysBefore, reminderHour, generatedAt);
    }
}
```

**Por qué dos métodos, no uno con un `enum` más grande.** `BuildCharge` necesita un `RecurringExpense` de verdad (para `RemindBeforeCharge`) y un `EstimatedCharge` ya calculado; `BuildUpcomingEvent` necesita un `UpcomingEvent` ya ensamblado (que ya no conserva el `RecurringExpense` original, solo los campos planos que le interesan a la Fase 2) y un `bool remindBeforeDeadline` aparte, porque `UpcomingEvent` nunca guardó ese dato. Forzarlos a una firma común habría significado inventar un tipo de unión que no existe en ningún otro sitio del proyecto.

**Ninguno de los dos recalcula ninguna fecha.** `chargeDate` viene de `RecurringExpenseOccurrences.FutureOccurrences` y `upcomingEvent` entero viene de `UpcomingEventCalculator.Calculate` — ambos de la Fase 2. Esta mini-fase solo decide cómo se *ve* un evento ya decidido, nunca cuándo ocurre.

**`BuildCharge` reutiliza `IcsFormatting.Escape` en el `SUMMARY`, igual que `BuildUpcomingEvent` en `SUMMARY`/`DESCRIPTION`.** El nombre de un gasto es texto libre ("Movistar, fibra" es un nombre válido), así que el `·` y el `,` del importe (`14,99`) pasan igual por el escapado — una coma de verdad en mitad de un `SUMMARY` sale como `14\,99`, no como `14,99`; es el comportamiento correcto de RFC 5545, confirmado por los propios tests (`BuildCharge_ProducesTheExactSummaryLine_ForAFixedAmount` espera literalmente `14\,99 €`, no `14,99 €`).

**Solo la fecha límite de baja lleva `DESCRIPTION`.** El apartado 11.3 da el texto exacto para ese caso ("Si no quieres renovar, avisa antes de esta fecha. Renovación: ...") pero no dice nada para fin de promoción/prueba/permanencia — así que esos tres se quedan solo con `SUMMARY`, en vez de inventar una descripción que la spec nunca pidió.

**El `DESCRIPTION` del `VALARM` reutiliza el `SUMMARY` del evento, no un texto propio.** RFC 5545 exige que todo `VALARM` con `ACTION:DISPLAY` lleve su propio `DESCRIPTION` — el apartado 11.3 no dice qué texto ponerle, así que se reutiliza el mismo `SUMMARY` que ya describe el evento: no hay nada más que decir que no esté ya ahí.

**`BuildTrigger` traduce "antelación" (días + hora) a una duración relativa a la medianoche del evento.** El ejemplo exacto de la spec — aviso a las 9:00 con 7 días de antelación → `TRIGGER:-P6DT15H` — no son "7 días antes" en sentido literal, sino "7×24 horas antes, menos las 9 horas que ya han pasado del día de aviso": 168 − 9 = 159 horas = 6 días y 15 horas. El método hace justo ese cálculo en minutos y lo parte en días/horas. Los rangos ya validados de `AppSettings` (`ReminderDaysBefore` 1-30, `ReminderHour` 0-23) garantizan que el resultado nunca sea cero o negativo, así que no hace falta ninguna comprobación extra para ese caso.

**El formato de duración omite la parte que falte, no la deja en cero.** Con antelación exacta de días completos (`ReminderHour = 0`) el resultado es `-P7D`, sin ningún `T`; con menos de un día completo (p. ej. 1 día de antelación a las 23:00, solo 1 hora de diferencia) es `-PT1H`, sin ningún `D`. Ambas formas son duraciones válidas de RFC 5545 — la gramática permite una parte de fecha sola, una parte de hora sola, o las dos juntas.

**`FormatAmount` es la primera vez que el backend convierte un `decimal` a texto para que lo lea una persona.** Hasta ahora el backend solo había *redondeado* importes para JSON (`ApiRounding`) o *parseado* texto hacia `decimal` (`Import/AmountParsing.cs`) — nunca al revés. `"0.00"` con `CultureInfo.InvariantCulture` fija siempre dos decimales (12 € sale como `12,00 €`, no `12 €`), y el `.Replace('.', ',')` final pasa del punto decimal invariante a la coma española que pide el ejemplo de la spec.

---

## `IcsCalendarBuilder.cs` — mini-fase C

```csharp
public static class IcsCalendarBuilder
{
    private const int WindowMonths = 12;

    public static string Build(IReadOnlyList<RecurringExpense> expenses, ILookup<int, ChargeRecord> chargesByExpense, DateOnly today, int reminderDaysBefore, int reminderHour, DateTimeOffset generatedAt)
    {
        var horizon = today.AddMonths(WindowMonths);
        var lines = new List<string> { "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//Subscription Manager//ES", "CALSCALE:GREGORIAN", "METHOD:PUBLISH", "X-WR-CALNAME:Subscription Manager" };

        foreach (var expense in expenses)
        {
            var charges = chargesByExpense[expense.Id].ToList();

            foreach (var chargeDate in RecurringExpenseOccurrences.FutureOccurrences(expense, today).TakeWhile(date => date <= horizon))
            {
                var estimatedCharge = EstimatedChargeCalculator.Calculate(expense, chargeDate, charges);
                lines.AddRange(IcsEventBuilder.BuildCharge(expense, chargeDate, estimatedCharge, reminderDaysBefore, reminderHour, generatedAt));
            }

            foreach (var upcomingEvent in UpcomingEventCalculator.Calculate(expense, today, charges, horizon))
            {
                lines.AddRange(IcsEventBuilder.BuildUpcomingEvent(upcomingEvent, expense.RemindBeforeDeadline, reminderDaysBefore, reminderHour, generatedAt));
            }
        }

        lines.Add("END:VCALENDAR");

        return string.Join("\r\n", lines.Select(IcsFormatting.FoldLine)) + "\r\n";
    }
}
```

**Un único método para los dos endpoints de la mini-fase D.** El apartado 7.4 pide `GET /api/calendar.ics` (todos los gastos) y `GET /api/expenses/{id}/calendar.ics` (uno solo) — la diferencia entera entre ambos es, literalmente, cuántos elementos trae `expenses`: una lista con todos los gastos activos, o una lista de un solo elemento. `Build` no sabe ni le importa cuál de los dos casos es; no hace falta ningún parámetro ni rama de código para distinguirlos.

**`today.AddMonths(12)`, no `today.AddDays(365)`.** El apartado 11.3 dice "de hoy a hoy + 12 meses" tal cual — un salto de 12 meses de calendario, no un número fijo de días (que variaría según los años bisiestos o qué meses concretos caigan en la ventana). `AddMonths` conserva el mismo día del mes siempre que el mes destino lo tenga (y lo recorta al último día si no, como el resto de .NET).

**Reutiliza el `UpcomingEventCalculator` de la Fase 2 con su nuevo parámetro `horizon`, no una copia con la ventana de 12 meses incrustada.** Ver la nota correspondiente en [Calculation.es.md](./Calculation.es.md) — ese método ganó un `horizon` opcional precisamente para que este `Build` pudiera pedirle la misma lógica de los cuatro tipos de evento con una ventana distinta, sin duplicar ni un `if`.

**Ningún filtro de `Status`/`IsIncomplete` aquí tampoco.** Igual que en `UpcomingEventCalculator`, `RecurringExpenseOccurrences.FutureOccurrences` ya devuelve una secuencia vacía para un gasto `Paused`/`Cancelled`/incompleto — así que un gasto así, simplemente, no aporta ningún evento de cobro al calendario, sin que `IcsCalendarBuilder` tenga que comprobarlo por su cuenta.

**Cada línea se pliega exactamente igual, venga de la cabecera, de un evento o del pie.** `lines.Select(IcsFormatting.FoldLine)` se aplica una sola vez, al final, sobre la lista entera ya completa — ninguna otra parte del código (ni `IcsEventBuilder`, ni las seis líneas de cabecera de aquí mismo) pliega nada por su cuenta; así el plegado es una propiedad de "cómo se serializa el documento completo", no de cada pieza que lo compone.

**El CRLF final no es solo el que separa la penúltima línea de `END:VCALENDAR`.** `string.Join("\r\n", ...)` deja la última línea (`END:VCALENDAR`) sin terminador detrás; el `+ "\r\n"` de después se lo añade — sin él, el fichero entero terminaría con un `END:VCALENDAR` sin salto de línea propio, lo que algunos lectores de `.ics` no aceptan bien.

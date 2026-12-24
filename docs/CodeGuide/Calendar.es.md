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

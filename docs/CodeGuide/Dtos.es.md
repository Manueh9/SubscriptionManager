# 🔬 Guía de Código — `DTO/`

[← Índice](./CodeGuide.es.md)

**Vacío temporalmente.** Los diez DTOs que documentaba este fichero dependían todos de `Subscription`/`Category`, borrados en la Fase 1 (mini-fase 2) — junto con los controllers que los usaban (ver [Controllers.es.md](./Controllers.es.md)). Hoy el proyecto no tiene ningún DTO.

Los DTOs nuevos llegarán con los controllers de `RecurringExpense`/`ChargeRecord`, en la siguiente mini-fase de la Fase 1 (ver el [Roadmap](../Roadmap/Roadmap.es.md)). El patrón de fondo no cambiará: un `record` por forma de dato que cruza la frontera HTTP, `*Request` para lo que entra y `*Response` para lo que sale, sin validar en el propio DTO más que lo que `[ApiController]` puede comprobar automáticamente (un enum con un valor no definido, por ejemplo) — las reglas de negocio de verdad siguen viviendo en el dominio. Esta guía se reescribirá de verdad en cuanto esos DTOs existan.

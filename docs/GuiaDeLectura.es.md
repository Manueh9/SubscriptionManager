# 🗺️ Guía de Lectura — cómo entender la app entera

Esta página no explica nada por sí misma — es el **orden** en el que leer todo lo demás para terminar entendiendo la aplicación completa: el backend, el frontend, y cómo se conectan entre sí, hasta el nivel de cada fichero y cada método. Pensada para alguien que no ha programado la app (pero no le tiene miedo a leer código), no solo para repasar algo que ya se conoce.

No es un documento nuevo que repita lo que ya existe — enlaza, en el orden que de verdad hace falta para que cada paso se apoye en el anterior, la documentación real del proyecto. Cada punto lleva una frase de qué vas a sacar de ahí y por qué toca justo ahora, antes del enlace.

No hace falta leerlo todo de una sentada — es largo a propósito (la app tiene unas 29.000 líneas de código entre backend y frontend). Puedes parar entre bloques; cada uno tiene sentido por sí solo una vez hecho el anterior.

---

## Bloque 0 — Qué es esto y por qué existe

1. **[README](../README.es.md)** — qué hace la app, con qué tecnologías, y cómo arrancarla en tu máquina. Dos minutos, para situarte.
2. **[Funcionalidades de la Aplicación](Features/Features.es.md)** — lo que la app hace hoy, descrito en lenguaje llano, sin nombrar ni un fichero de código. Si solo vas a leer un documento de toda esta guía, que sea este.

## Bloque 1 — El porqué, sin tecnicismos

3. **[Conceptos y Funcionamiento Interno](Concepts/Concepts.es.md)** — el documento pensado explícitamente para quien no escribe código a diario: qué es una API REST, por qué hay una base de datos, qué es la inyección de dependencias, por qué el código está repartido en capas. Sin esto, el resto de la guía te va a sonar a jerga suelta.

## Bloque 2 — El mapa, antes de entrar en el detalle

4. **[Arquitectura y Ciclo de Vida de una Petición](Architecture/Architecture.es.md)** — el diagrama de alto nivel: qué pasa desde que arranca el proceso del backend hasta que atiende una petición, sin bajar todavía al cuerpo de cada método.
5. **[Base de Datos](Database/Database.es.md)** — qué tablas hay, qué guarda cada una, y cómo se relacionan entre sí — el terreno sobre el que se apoya todo lo que viene después.

## Bloque 3 — El backend, pieza a pieza

Esto es lo más largo y lo más técnico de toda la guía: la [Guía de Código](CodeGuide/CodeGuide.es.md) explica el backend **línea a línea**, casi siempre citando el código real. Dentro de esa carpeta, el orden que de verdad ayuda a entender — cada pieza se apoya en la anterior — no es el orden en que se construyó, es este:

6. **[CodeGuide.es.md](CodeGuide/CodeGuide.es.md)** — primero solo su sección "Cómo funciona todo junto": un recorrido real, con SQL capturado de verdad, de crear un gasto, registrar un cobro, y consultar el resumen. Después, `Program.cs` línea a línea — el único fichero que se ejecuta siempre, de arriba a abajo, al arrancar.
7. **[Domain.es.md](CodeGuide/Domain.es.md)** — las clases que representan los conceptos reales (un gasto, un cobro, un cambio de precio...) y las reglas que nunca se pueden saltar, viva quien viva fuera.
8. **[Persistence.es.md](CodeGuide/Persistence.es.md)** — cómo esas clases llegan a guardarse en el fichero SQLite, y cómo se migra el esquema cuando el modelo cambia.
9. **[Infrastructure.es.md](CodeGuide/Infrastructure.es.md)** — lo que envuelve cada petición por fuera: manejo de errores centralizado, y las comprobaciones de seguridad que impiden que la API sea alcanzable desde fuera de tu propio ordenador.
10. **[Calculation.es.md](CodeGuide/Calculation.es.md)** — el núcleo de negocio puro: fechas de cobro, coste anual/mensual, previsión, resumen del panel. Nada de base de datos aquí, solo fórmulas.
11. **[Catalog.es.md](CodeGuide/Catalog.es.md)** — el catálogo embebido de ~33 servicios españoles conocidos, que rellena datos por ti al dar de alta un gasto.
12. **[Import.es.md](CodeGuide/Import.es.md)** — el importador de extractos bancarios: de un fichero `.xlsx`/`.csv` a gastos reconocidos. El subsistema más grande e intrincado del proyecto.
13. **[Imports.es.md](CodeGuide/Imports.es.md)** — la capa de sesión que sostiene una importación mientras dura (ojo: carpeta y documento distintos de `Import.es.md`, a pesar del nombre casi igual).
14. **[Calendar.es.md](CodeGuide/Calendar.es.md)** — cómo se genera el fichero `.ics` que puedes añadir a tu calendario.
15. **[Backup.es.md](CodeGuide/Backup.es.md)** — exportar e importar una copia de seguridad completa de tus datos.
16. **[Wallos.es.md](CodeGuide/Wallos.es.md)** — importar desde Wallos, otra herramienta de gestión de suscripciones.
17. **[Demo.es.md](CodeGuide/Demo.es.md)** — el modo demo: 14 gastos de ejemplo para probar la app sin tus propios datos.
18. **[Dtos.es.md](CodeGuide/Dtos.es.md)** — la forma exacta en la que los datos viajan por HTTP, de entrada y de salida.
19. **[Controllers.es.md](CodeGuide/Controllers.es.md)** — el último, a propósito: los diez controllers que exponen todo lo de arriba como endpoints REST. Se entienden mejor ahora que ya conoces cada pieza que orquestan.

## Bloque 4 — El contrato visto desde fuera

20. **[Referencia de la API](Api/Api.es.md)** — todos los endpoints, uno a uno, con sus peticiones y respuestas reales. Con el backend ya entendido, esto se lee como un resumen, no como información nueva.

## Bloque 5 — El frontend, y cómo se une con el backend

21. **[Frontend.es.md](CodeGuide/Frontend.es.md)** — el equivalente de la Guía de Código, pero para las 7 pantallas de la app y el menú de ajustes. El documento más largo de todos — ve pantalla a pantalla, en el mismo orden en que se construyeron.
22. **[Interaccion.es.md](CodeGuide/Interaccion.es.md)** — el último eslabón: un ejemplo real, de principio a fin, de un clic en el frontend llegando hasta el backend y volviendo. Si solo vas a leer **un** documento técnico de toda esta guía, que sea este o el punto 6 — son los dos que de verdad "unen todo".

## Bloque 6 — Cómo se sabe que funciona, y qué falta

23. **[Guía de Pruebas](Testing/Testing.es.md)** — qué prueba cada test automatizado, y cómo probar la app a mano.
24. **[Hoja de Ruta](Roadmap/Roadmap.es.md)** — qué está hecho (todo, a fecha de la versión `0.2.0`) y qué queda por delante.

---

## Lo que esta guía deja fuera, a propósito

- **[Especificación de la V1](Specification/SpecificationV1.es.md)** — el documento que manda sobre cualquier otro si hay contradicción, pero escrito como referencia para quien programa la app (originalmente, para guiar a un agente de código), no como lectura de aprendizaje. Consúltalo si quieres el porqué exacto de una regla muy concreta.
- **[Diseño — Dashboard](Design/Dashboard.es.md)** — la referencia visual (colores, animaciones, layout) que siguió el frontend. Útil si lo que te interesa es el diseño, no el código.
- **[Alcance del Proyecto](ProjectScope/ProjectScope.es.md)** y **[Registro de Cambios](../CHANGELOG.es.md)** — contexto de gestión del proyecto, no de cómo funciona la app por dentro.

---

<p align="center"><sub>Última actualización: 2026-12-27 (proyecto en la versión <code>v0.2.0</code>)</sub></p>

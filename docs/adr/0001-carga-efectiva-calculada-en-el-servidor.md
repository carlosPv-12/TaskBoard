# ADR 0001 · La carga efectiva se calcula en el servidor

- **Estado:** aceptada (fase 1 del gimnasio)
- **Fecha:** 2026-12-15

## Contexto

Un mismo número en el campo «peso» significa cosas distintas según el ejercicio: en press banca son los kilos de la barra; en curl con mancuernas son los kilos de **cada** mancuerna; en dominadas es el lastre añadido, y lo que se levanta de verdad es el peso corporal más ese lastre. Si el volumen y los récords usan el número tal cual, las gráficas mienten (unas dominadas sin lastre darían volumen 0).

## Decisión

- Cada ejercicio declara cómo se carga (`LoadMode`: External, PerHand, Bodyweight, RepsOnly), un factor de peso corporal y si es unilateral.
- En cada serie se guarda **solo lo que el usuario escribió** (`Weight`).
- La **carga efectiva** (`Services/LoadCalculator.cs`) se calcula en el servidor cada vez que se devuelve una serie, un resumen o una estadística. Nunca se guarda.
- El peso corporal de cada fecha sale de las mediciones (`BodyWeightTimeline`): la última anterior o igual a ese día; si no hay, la primera posterior; si no hay ninguna, la carga queda sin calcular y la pantalla lo avisa.
- Volumen = carga efectiva × repeticiones (× 2 si el ejercicio es unilateral). 1RM = fórmula de Epley, solo con series de hasta 12 repeticiones.
- Angular solo muestra lo que la API devuelve (`effectiveLoadKg`, `volumeKg`).

## Consecuencias

- Corregir el tipo de carga de un ejercicio, o añadir una medición de peso con fecha pasada, corrige **todo el histórico** sin migrar datos.
- Una sola implementación de la fórmula, con tests (`LoadCalculatorTests`), en vez de una copia en cada pantalla.
- Cada consulta de estadísticas necesita la línea temporal de peso corporal del usuario (una consulta pequeña más).
- Si cambia la fórmula, cambian también los números antiguos; es lo deseado, pero hay que tenerlo presente al comparar con capturas viejas.
- Un resumen guarda `BodyWeightKg` al terminar el entreno solo como referencia para mostrarlo; no se usa para recalcular.

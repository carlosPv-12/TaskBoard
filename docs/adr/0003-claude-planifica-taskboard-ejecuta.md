# ADR 0003: Claude planifica, TaskBoard ejecuta

- **Estado:** aceptada (hito 2.1)
- **Fecha:** 2026-12-17

## Contexto
La fase 2 quiere que Claude prepare el día (tareas, horario, tiempo) y que la app lo muestre y lo registre. Hacía falta decidir dónde viven las reglas, cómo entra Claude y qué puede hacer solo.

## Decisión
1. **Claude entra por un servidor MCP propio** (`/mcp`, HTTP sin estado) dentro de la misma API, con tokens personales con permisos, caducidad y revocación. Esos tokens no valen en la API REST.
2. **Las reglas están en servicios del servidor** (`TaskService`, `DayService`, `TimeService`) que usan por igual la app y las herramientas. El %, las horas y los solapes los calcula y valida el servidor, no Claude.
3. **Claude propone y apunta; las decisiones de «hecho» son de la persona.** Las herramientas que completan piden confirmación en su descripción y la app pregunta antes de marcar un bloque o un hábito.
4. **Las horas del horario son de Madrid** y los instantes se guardan en UTC. Un único servicio (`MadridClock`) convierte.
5. **El tiempo registrado no se borra al borrar otra cosa** (tarea, bloque, área): es la medida del avance del plan.

## Alternativas descartadas
- **Que la app llame a la API de Claude** para planificar: exige una clave con coste por uso en el servidor y duplica lo que ya hace la app de Claude.
- **Dar a Claude la sesión normal (JWT):** acceso total, sin permisos parciales ni revocación por conexión.
- **Un proceso MCP aparte:** otro despliegue y las mismas reglas escritas dos veces.

## Consecuencias
- La app funciona sin Claude: todo se puede crear a mano.
- Los avisos de un plan creado por Claude se programan al abrir la app (no hay notificaciones push).
- La confirmación antes de marcar algo depende de que Claude respete la descripción de la herramienta; el servidor no puede comprobarlo. Ver el [modelo de amenazas](../seguridad/modelo-amenazas-fase-2.md).

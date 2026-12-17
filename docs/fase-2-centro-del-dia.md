# TaskBoard · Fase 2: el centro del día

> Especificación escrita por Claude (chat del proyecto PLAN 2027, que hace de orquestador) el 17 dic 2026, tras las respuestas de Carlos.
> **Sustituye** a `docs/fase-2-cerebro.md`: lo de aquel documento sigue valiendo y está integrado en el bloque G.
> La ejecuta **Claude Code** en `C:\Users\carlos\TaskBoard`, rama `feat/fase-2-centro-del-dia`. Al final está el **mensaje para pegar en Claude Code**.

## La idea
TaskBoard deja de ser "una app de tareas, hábitos y gimnasio" y pasa a ser **el centro del día de Carlos**:

- **Inicio**: una pantalla nueva con **widgets** que Carlos coloca a su gusto. Muestra el horario de hoy, el entreno que toca, las tareas largas con su barra de %, los hábitos de hoy y el avance del Plan 2027.
- **Claude organiza y TaskBoard ejecuta.** Por el conector (servidor MCP), Claude mete las tareas largas, los hábitos y el **horario de cada día**. Carlos solo hace las cosas y lo ve todo en un sitio.
- **El tiempo se cuenta solo.** Carlos le dice a Claude en el chat "empiezo con PortSwigger" y "ya he acabado", y Claude registra ese tiempo en la tarea y en el bloque del día. Carlos también puede usar los botones ▶ y ⏹ de la app. Las horas por área alimentan el % de avance del plan.
- **Hecho es hecho de verdad:** un bloque o tarea solo se marca como completado cuando Carlos lo confirma. La app pregunta "¿Has terminado?" al llegar al tiempo previsto, y Claude debe preguntar antes de marcar.
- **Nada de chat dentro de TaskBoard:** para hablar con el cerebro se usa la app de Claude con el conector. Inicio tiene un botón que la abre.

## Navegación nueva
Barra inferior (móvil) y lateral (escritorio): **Inicio · Tareas · Hábitos · Gimnasio · Cerebro**. Ajustes sigue en la cabecera.
- Inicio es la pantalla por defecto (`/` → `/home`).
- Dentro de Gimnasio, las pestañas pasan a ser: **Entreno · Calendario · Rutinas · Ejercicios · Progreso**.

## Orden y dos despliegues
| Hito | Bloques | Qué tiene Carlos al desplegar |
| --- | --- | --- |
| **2.1** | A tokens y MCP base · B Ejercicios separado · C tareas largas · D horario del día · E tiempo | Claude ya puede planificar su día y contar el tiempo; tareas con % |
| **2.2** | F Inicio con widgets · G cerebro ("+ Idea", pestaña Cerebro y datos del Plan 2027) · H calidad | La pantalla principal completa |

Un commit por bloque. Antes de cada bloque, 3 líneas con lo que se va a tocar. Hay que enseñar el SQL de cada migración antes de aplicarla.

---

## A. Tokens personales y servidor MCP base
Igual que en `docs/fase-2-cerebro.md`, secciones A y D. Resumen:
- `ApiToken`: hash SHA-256, prefijo `tb_pat_`, scopes, caducidad obligatoria, revocación, último uso y límite de peticiones. Pantalla **Ajustes → Conexiones**, con las instrucciones para la app de Claude y para Claude Code.
- Registro de uso (`ApiAuditLog`), sin contenido de notas ni tokens.
- `/mcp` con `ModelContextProtocol.AspNetCore` (Streamable HTTP). Autenticación con el token como clave de API. Cada herramienta comprueba su scope y lleva título en español y anotaciones de solo lectura.
- **Scopes:** `brain:read`, `brain:write`, `gym:read`, `gym:write`, `habits:read`, `habits:write`, `tasks:read`, `tasks:write`, `day:read`, `day:write`, `time:write`.
- Las herramientas de cada bloque se describen en ese bloque. En A van solo `gym_*` y `cuerpo_resumen` (lectura).

## B. Gimnasio: Ejercicios en su propia pestaña
- La sección de ejercicios sale de Rutinas y pasa a la pestaña nueva **Ejercicios** (`/gym/exercises`). Ahí se crean, se editan, se buscan y se clasifican ("Clasificar cómo se cargan").
- Cada ejercicio muestra el tipo de carga, sus músculos, en qué rutinas está y su última marca. Al tocarlo, se abre su progreso.
- **Rutinas** queda solo para rutinas. Al añadir un ejercicio a una rutina, el buscador ofrece "＋ Crear ejercicio nuevo" sin salir de la pantalla.
- Herramienta MCP `gym_ejercicios_listar`.

## C. Tareas: simples y largas, con barra de %

### Modelo
- **`Area`** (por usuario; se crean las de serie): Ciberseguridad, Programación, IA, Inglés, Portfolio, Arquitectura, Dinero y Personal. Campos: `Name`, `Color`, `Icon`, `WeeklyGoalMinutes` (objetivo semanal), `SortOrder`.
- **`TaskItem`** amplía el actual sin romper nada (las tareas actuales quedan como `Simple`, sin área):

| Campo nuevo | Tipo | Para qué |
| --- | --- | --- |
| `Kind` | enum `Simple`, `Course` (curso o ruta), `Project` (proyecto), `Goal` (examen o meta con fecha) | Cómo se muestra |
| `AreaId` | int? | Área del plan |
| `ParentId` | int? | Subtareas (un solo nivel). Un proyecto tiene pasos; un curso, sus módulos |
| `Description`, `Url` | | Enlace al curso o al repositorio |
| `Status` | enum `Pending`, `InProgress`, `Paused`, `Done` | `IsDone` se mantiene en sincronía (compatibilidad) |
| `StartDate`, `DueDate` | date? | Las metas con fecha muestran cuenta atrás |
| `TargetMinutes` | int? | Horas objetivo (ej. CS50P ≈ 40 h) |
| `ProgressMode` | enum `Manual`, `Subtasks`, `Time` | De dónde sale el % |
| `ProgressPercent` | int? | Solo en modo `Manual` (lo pone Carlos o Claude: "voy por la semana 3 de 10") |
| `ExternalKey` | nvarchar(80)? | Clave estable para que Claude actualice sin duplicar (`plan:cs50p`, `examen:cjca`). Única por usuario |
| `Source` | `App` o `Claude` | Quién la creó |
| `SortOrder` | int | |

- **Porcentaje calculado en el servidor:**
  - `Manual`: el valor guardado.
  - `Subtasks`: subtareas hechas ÷ total.
  - `Time`: tiempo registrado ÷ `TargetMinutes`, con un máximo del 100 %.
  - Una tarea `Done` siempre está al 100 %.

### Pantalla Tareas (rehecha)
- Arriba, filtros por chips: Todas · Hoy · Largas · por área.
- Las **tareas largas** son tarjetas con:
  - icono del tipo, color del área, título y **barra de progreso** (como la de Claude: fina, animada y con el % a la derecha);
  - horas hechas / objetivo y fecha límite con cuenta atrás si la hay ("CJCA · faltan 72 días");
  - botón ▶ para empezar el cronómetro;
  - al tocarla se abre el detalle: subtareas con casillas, registro de tiempos y notas.
- Las **tareas simples** van en una lista compacta debajo, como ahora.
- Crear tarea: primero se elige el tipo y luego aparecen solo los campos que tocan.

### Herramientas MCP
- `tareas_listar(filtro?)`: lectura.
- `tareas_guardar(...)`: crea o actualiza por `externalKey` (*upsert*), con subtareas.
- `tareas_progreso(id|externalKey, porcentaje? | subtareaHecha?)`.
- `areas_listar` y `areas_objetivos(area, minutosSemana)`.

## D. Horario del día ("nota del día")

### Modelo
- **`DayPlan`**: `UserId`, `Date` (única por usuario), `Note` (markdown corto: foco del día y nivel de día), `CreatedBy` (`App` o `Claude`).
- **`DayBlock`**:
  - `DayPlanId`, `Start`, `End` (hora local, Europe/Madrid) y `Title`;
  - `Kind`: `Study`, `Gym`, `Habit`, `Break` u `Other`;
  - `AreaId?` y `TaskItemId?` (el bloque "Ciberseguridad 9:00-11:30" puede ir ligado a la tarea larga "PortSwigger Apprentice");
  - `RoutineId?`, en los bloques de gimnasio;
  - `PlannedMinutes`, calculado a partir de las horas;
  - `Status`: `Pending`, `InProgress`, `Done` o `Skipped`;
  - `Details`: markdown con la parte exacta del curso ("CS50P semana 1, vídeo + problem set 1").

### Comportamiento
- **Minutos reales** de un bloque: la suma de sus `TimeEntry`. La barra muestra real / previsto.
- **Bloque actual:** el que contiene la hora actual, resaltado. Si está `Pending` y llega su hora, la app avisa con notificación local: "Toca Ciberseguridad (2 h 30 min) · ▶ Empezar".
- **"¿Has terminado?":** cuando el tiempo real llega al previsto, la app pregunta con un aviso y un diálogo al volver a la app. Opciones: Sí, terminar · Necesito 15 min más · Lo dejo aquí (`Skipped` con lo hecho). **Nunca se marca sola.**
- Los bloques de gimnasio enlazan con el entreno: "Empezar" abre el entreno de esa rutina. Al terminar el entreno, la app **pregunta** si marca el bloque.
- Los bloques de hábito (movilidad, por ejemplo) se marcan como hechos a la vez que el hábito, también preguntando.
- Si no hay plan para hoy: "Claude aún no ha preparado tu día. Di 'empezar el día' en la app de Claude", o "Crear a mano".

### Pantalla
Se ve en el widget **Hoy** de Inicio y en la vista completa `/day/:fecha`. Esa vista tiene:
- una línea de tiempo vertical (horas a la izquierda y bloques con el color del área);
- la nota del día arriba;
- un resumen abajo: horas de estudio de hoy por área, frente a lo previsto;
- navegación ← día anterior / día siguiente →.

### Herramientas MCP
| Herramienta | Scope | Notas |
| --- | --- | --- |
| `dia_obtener(fecha?)` | day:read | Plan, bloques, estado y tiempos reales |
| `dia_planificar(fecha, nota, bloques[])` | day:write | Crea o sustituye el plan. Si ya hay tiempo registrado en algún bloque, no lo borra: devuelve un error salvo que vaya `reemplazar=true`, y aun así conserva los tiempos ligándolos a la tarea |
| `dia_bloque_actualizar(id, ...)` | day:write | Mover o cambiar un bloque ("retrasa el gimnasio a las 20:00") |
| `dia_bloque_completar(id, estado)` | day:write | **La descripción obliga a Claude a preguntar antes a Carlos:** "Solo llama a esta herramienta cuando Carlos haya confirmado explícitamente que ha terminado o que lo salta" |

## E. Tiempo: cronómetros y registro desde Claude

### Modelo `TimeEntry` (ampliado)
- `TaskItemId` pasa a ser **opcional**.
- Campos nuevos: `DayBlockId?`, `AreaId?` (se copia de la tarea o del bloque), `Source` (`App`, `Claude` o `Manual`) y `Note?`.
- Regla: debe tener al menos una tarea, un bloque o un área.
- **Solo un cronómetro en marcha a la vez.** Al empezar otro, se para el anterior a esa hora (sin preguntar) y se avisa.

### Cómo se registra
1. **Claude en vivo:** Carlos dice "empiezo PortSwigger".
   - Claude llama a `tiempo_empezar(tarea|bloque)`.
   - Al decir "acabo", Claude llama a `tiempo_parar()` y le pregunta si marca el bloque o la tarea como hechos.
2. **Claude a posteriori:** "he estado de 9:10 a 11:40 con PortSwigger". Claude llama a `tiempo_registrar(tarea|bloque|area, inicio, fin, nota?)`.
   - Se rechazan los tramos que se solapan con otros y se devuelve cuáles chocan.
   - También se rechazan los de más de 8 h y los que acaban en el futuro.
3. **En la app:** ▶ y ⏹ en las tareas largas, en los bloques del día y en el widget de Inicio. Se pueden corregir a mano en el detalle de la tarea.

Al empezar un tramo, si la hora cae dentro de un bloque del día del mismo área o tarea, el tramo **se liga solo a ese bloque**.

### Herramientas MCP
- `tiempo_empezar`, `tiempo_parar` y `tiempo_registrar`.
- `tiempo_resumen(desde, hasta)`: minutos por área y por tarea frente a los objetivos semanales.

**Cálculo de horas del plan** (para el widget del Plan 2027 y el cierre del día): horas reales del año = suma de los `TimeEntry` con área de estudio (todas menos Personal) desde el 17 dic 2026. Fórmula de avance (la del cerebro): `% horas (reales ÷ 1.320) × 0,6 + % hitos × 0,4`. Los hitos son las tareas `Goal` hechas ÷ el total de tareas `Goal` del plan.

## F. Inicio con widgets

### Modelo
`UserDashboard`: `UserId` y `LayoutJson`. El JSON es una lista ordenada de `{ id, type, size: "S"|"M"|"L", settings }`, con un número de versión para migrar el formato en el futuro.

### Rejilla
- **En el móvil**, 2 columnas: S ocupa 1×1, M ocupa 2×1 y L ocupa 2×2.
- **En el escritorio**, 4 columnas con la misma lógica.
- **Modo edición:**
  - se entra con el botón ✏️ o con una pulsación larga;
  - los widgets tiemblan levemente y se arrastran para ordenarlos (Angular CDK drag-drop);
  - cada uno tiene un menú: Tamaño S/M/L · Ajustes · Quitar;
  - abajo está el botón **"＋ Añadir widget"**, que abre el catálogo con una vista previa de cada widget.
- Se guarda en el servidor: el mismo diseño en la web y en el móvil.
- **Diseño por defecto:** Hoy (L) · Gimnasio (M) · Hábitos de hoy (M) · Tareas largas (M) · Plan 2027 (M) · Preguntar a Claude (S) · Cuerpo (S).

### Catálogo
| Widget | Tamaños | Qué muestra |
| --- | --- | --- |
| **Hoy** | M, L | Bloques del día con hora. El actual va resaltado con su barra real/previsto y ▶ ⏹. Los hechos, tachados. En L, la nota del día |
| **Cronómetro** | S, M | Lo que está en marcha ahora, con el tiempo en grande y ⏹. Si no hay nada, el siguiente bloque con ▶ |
| **Gimnasio** | S, M, L | "Hoy toca Tirón" con **Empezar**. Racha de semanas cumpliendo, entrenos esta semana (3/5), últimos récords y **ejercicios que han mejorado** este mes (1RM estimado ↑ %) |
| **Hábitos de hoy** | S, M | Casillas grandes para marcar con un toque, la racha de cada uno y X/7 esta semana |
| **Tareas largas** | M, L | Las tareas largas en curso con la barra de %, horas y cuenta atrás. Ajuste: por área |
| **Plan 2027** | M, L | Anillo con el % de avance del plan. Barras de horas por área esta semana frente al objetivo. Próximos exámenes con cuenta atrás. En L, también "semana de descarga" y nivel del día |
| **Cuerpo** | S, M | Peso actual, cambio en 30 días y minigráfica |
| **Cerebro** | M | Lo que Claude te ha preguntado (pendientes de `Para-Carlos.md`) y el número de capturas sin procesar |
| **Preguntar a Claude** | S | Abre la app de Claude (enlace `https://claude.ai`; en Android, la app si está instalada) |

Cada widget pide sus datos a un endpoint propio (`GET /api/home/widgets/{type}`) y se refresca al volver a la app y cada minuto si tiene un cronómetro. Cada widget tiene su esqueleto de carga y su estado vacío con una acción.

**Diseño:** el mismo estilo actual (fondo oscuro y acento naranja), tarjetas con esquinas redondeadas y números grandes. Animaciones suaves: barras que se llenan y el ✓ al completar. Hay que pasar `npm run test:mobile` a 360 px.

## G. Cerebro: "+ Idea", pestaña Cerebro y datos del plan
Igual que en `docs/fase-2-cerebro.md`, secciones B y C:
- caché de notas desde la API de GitHub con un token que solo da acceso a `cerebro-2027`;
- las capturas son archivos nuevos en `00-Bandeja/Capturas/`;
- la pestaña Cerebro tiene Hoy, Buscar, Nota (con DOMPurify) y Mis capturas;
- botón "+ Idea" con cola sin conexión;
- herramientas `cerebro_*`.

Lo nuevo aquí: el widget **Cerebro** y el **Plan 2027** leen de `BrainQueryService.GetStatus()`.

## H. Calidad
- **Pruebas:**
  - cálculo del % (los 3 modos);
  - solapes y límites de `tiempo_registrar`;
  - un solo cronómetro activo;
  - enlace automático del tramo al bloque;
  - `dia_planificar` sin perder tiempos;
  - scopes de cada herramienta MCP;
  - el `LayoutJson` (validación y tipos desconocidos ignorados);
  - y todo lo de la especificación anterior: tokens, rutas y capturas.
- **Modelo de amenazas** STRIDE en `docs/seguridad/modelo-amenazas-fase-2.md`.
- **ADR:**
  - `0002-cerebro-via-api-de-github.md`;
  - `0003-claude-planifica-taskboard-ejecuta.md`: por qué Claude escribe por MCP en vez de que la app interprete las notas.
- **Datos actuales:** no se pierde nada. Las tareas actuales pasan a `Simple` y los tiempos actuales conservan su tarea.
- Al cerrar cada hito: README, `docs/fase-2-resultado.md` con la guía de prueba, capturas a 360 px en `docs/capturas/fase-2/` y APK de depuración (1.3 en el hito 2.1 y 1.4 en el 2.2).

---

## Lo que hace Carlos
1. Token de GitHub de grano fino (solo `cerebro-2027`, *Contents: Read and write*, 90 días). Hace falta para el bloque G, no antes.
2. En Obsidian → Ajustes → Git: "Auto pull interval" = 10 y "Pull on startup" activado.
3. Al desplegar cada hito: copia de la base de datos (la hace Claude desde la terminal de Coolify), variables `Brain__*` en Coolify y el conector en la app de Claude con un token creado en Ajustes → Conexiones.

## Lo que hace el orquestador (el chat del proyecto) en el cerebro
Actualizar los rituales para que usen el conector:
- **"empezar el día":** crea el horario con `dia_planificar`.
- **"cierre del día":** lee `tiempo_resumen` y `dia_obtener`, actualiza las métricas y prepara el día siguiente.
- **Revisión mensual:** crea o actualiza las tareas largas del mes con `tareas_guardar` y su `externalKey`.

## Mensaje para pegar en Claude Code
PowerShell en `C:\Users\carlos\TaskBoard` → `claude` (conversación **nueva**) → pegar:

```
Lee docs/fase-2-centro-del-dia.md entero (sustituye a docs/fase-2-cerebro.md, que también debes leer porque
se referencia). Es la especificación de la fase 2 escrita por el orquestador.
Crea la rama feat/fase-2-centro-del-dia desde main. Empieza por el hito 2.1 (bloques A, B, C, D y E), en orden.
Antes de cada bloque, dime en 3 líneas qué vas a tocar. Si algo choca con el código actual, para y pregúntame.
Enséñame el SQL de cada migración antes de aplicarla en local (Docker Desktop abierto) y espera mi visto bueno.
Comprueba que ModelContextProtocol.AspNetCore existe y usa la versión estable más reciente.
Un commit por bloque. Compila API y web y pasa las pruebas (dotnet test y npm run test:mobile) en cada bloque.
No leas .env ni escribas secretos en el repositorio.
Al acabar el hito 2.1: docs/fase-2-resultado.md, capturas a 360 px, APK de depuración 1.3, y para para que
lo revisemos y despleguemos antes de empezar el 2.2. Haz /remote-control para que pueda seguir desde el móvil.
```

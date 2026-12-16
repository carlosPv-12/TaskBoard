# TaskBoard · Fase 1: gimnasio de verdad

> Especificación escrita por Claude (chat del proyecto PLAN 2027, que hace de orquestador) el 14 dic 2026.
> La ejecuta **Claude Code** en `C:\Users\carlos\TaskBoard`. Al final está el **mensaje para pegar en Claude Code**.

## Por qué
Lo que falla hoy (revisado en el código):

| Problema | Dónde | Consecuencia |
| --- | --- | --- |
| No existe "terminar entreno" | `WorkoutSession` no tiene inicio, fin ni estado | El entreno "se queda en el aire"; la duración es a mano |
| Volumen = peso × repeticiones | `WorkoutSessionsController.GetProgress` | Dominadas y fondos suman 0; mancuernas cuentan la mitad |
| La rutina solo guarda el orden | `RoutineExercise` | La app no sabe qué series y repeticiones tocaban |
| Rutinas usadas no se pueden borrar | `RoutinesController.Delete` (bien hecho: protege el historial) | Las 5 rutinas antiguas no se pueden quitar de la vista |
| No hay datos del cuerpo | No existe tabla | Imposible calcular peso corporal en dominadas, fuerza relativa, % de grasa |

## Orden de trabajo (un commit por bloque)
1. **Datos del cuerpo** (B) → necesario para el peso corporal.
2. **Tipo de carga por ejercicio** (A) + clasificación de los ejercicios.
3. **Objetivos en la rutina, rutina del día y archivar** (C).
4. **Entreno con inicio y fin: botón Terminar** (D).
5. **Estadísticas nuevas** (E).
6. Pruebas, migraciones revisadas, versión de Android.

Cada bloque: modelo → migración EF Core → DTO → controlador → servicio Angular → pantalla → pruebas. Nombres en el estilo actual del repo (inglés en código, español en la interfaz y los comentarios).

---

## A. Tipo de carga por ejercicio

### Modelo (`Exercise`)
| Campo nuevo | Tipo | Para qué |
| --- | --- | --- |
| `LoadMode` | enum `External` (0, por defecto) · `PerHand` · `Bodyweight` · `RepsOnly` | Cómo se convierte lo que apuntas en **carga efectiva** |
| `BodyweightFactor` | `decimal(4,2)?` | Parte del peso corporal que mueves (solo `Bodyweight`) |
| `IsUnilateral` | `bool` | Las repeticiones son por lado (remo con mancuerna, búlgara, Pallof) |
| `SecondaryMuscleGroups` | `string` (lista separada por comas) | Cuentan **media serie** en "series por músculo" |

`Type` (`Strength` / `Time`) se queda como está: dice **qué** apuntas; `LoadMode` dice **cómo se cuenta**.

### Carga efectiva de una serie (un solo sitio: `Services/LoadCalculator.cs`)
| `LoadMode` | Lo que apuntas | Carga efectiva |
| --- | --- | --- |
| `External` (barra, máquina, polea) | kg totales | `peso` |
| `PerHand` (mancuernas) | kg **de una mancuerna** | `peso × 2` si es bilateral; `peso` si es unilateral |
| `Bodyweight` (dominadas, fondos, flexiones) | kg de **lastre** (negativo = asistencia en máquina) | `pesoCorporal × factor + lastre` |
| `RepsOnly` (rueda abdominal, elevaciones de piernas, dead bug) | nada | sin carga; se mide en repeticiones |

- **Peso corporal del día:** la última medición de `BodyMeasurement` en esa fecha o antes. Si no hay ninguna, se usa la más antigua posterior; si no hay ninguna, `Bodyweight` se trata como `RepsOnly` y la pantalla avisa: "Apunta tu peso en Mi cuerpo para calcular la carga".
- **Volumen de la serie** = carga efectiva × repeticiones × (2 si `IsUnilateral`).
- Al apuntar mancuernas, la tarjeta muestra "25 kg × 2 = 50 kg"; en peso corporal, "Peso corporal (78 kg) + 10 kg de lastre".

### Factores (de estudios con báscula y plataformas de fuerza)
| Ejercicio | Factor | Fuente |
| --- | --- | --- |
| Dominadas y dominadas supinas | 1,00 | Cuelgas de la barra: mueves todo el cuerpo (ExRx; otras fuentes dan 0,88-0,95) |
| Fondos en paralelas | 0,95 | Solo quedan fuera parte de los antebrazos y manos |
| Flexiones normales | 0,65 | Entre 62 % y 75 % según la posición (Suprak 2011; Ebben 2011) |
| Flexiones de rodillas | 0,50 | 49-62 % en los mismos estudios |
| Flexiones con pies elevados | 0,70 | |
| Remo invertido | 0,60 | Estimado; editable |

El factor se puede editar en el diálogo del ejercicio. Los valores son aproximados y lo importante es que **sean constantes**: así las gráficas comparan bien contigo mismo.

### Clasificación de tus ejercicios
Endpoint de una sola vez `POST /api/exercises/auto-classify` (solo los del usuario y solo los que aún están en `External` sin tocar): aplica reglas por nombre normalizado (sin tildes, minúsculas, ya existe `normalize-text`) y **devuelve la lista de cambios** para que la pantalla los muestre antes de confirmar (`?dryRun=true` primero).

| Contiene… | `LoadMode` | Factor | Unilateral | Secundarios |
| --- | --- | --- | --- | --- |
| "dominada" | Bodyweight | 1,00 | no | Bíceps |
| "fondos" | Bodyweight | 0,95 | no | Tríceps, Hombro |
| "flexion" | Bodyweight | 0,65 | no | Tríceps, Hombro |
| "mancuerna", "curl martillo", "elevaciones laterales", "pajaros" | PerHand | — | no | — |
| "remo con mancuerna", "bulgara" | PerHand | — | **sí** | Glúteo (búlgara) |
| "rueda abdominal", "elevaciones de piernas", "dead bug", "pallof" | RepsOnly | — | Pallof: sí | — |
| "plancha" | (ya es `Time`) | — | lateral: sí | — |
| "press banca", "press inclinado" | External | — | no | Tríceps, Hombro |
| "remo", "jalon", "pullover" | External | — | no | Bíceps (remo, jalón) |
| "sentadilla", "prensa" | External | — | no | Glúteo |
| "peso muerto rumano", "hip thrust" | External | — | no | Isquios / Glúteo |
| "press militar" | External | — | no | Tríceps |

Las dominadas **lastradas** del lunes y las dominadas del jueves son el mismo ejercicio: el lastre se apunta en el campo de peso (0 si no llevas).

### Pantallas
- **Diálogo de ejercicio:** selector "Cómo se carga" con 4 opciones con icono (barra/máquina, mancuernas, peso corporal, solo repeticiones), factor (si es peso corporal), interruptor "Por lado" y músculos secundarios (chips).
- **Tarjeta de serie:** la etiqueta del campo cambia: "kg" · "kg por mancuerna" · "lastre (kg)" · sin campo de peso.

---

## B. Mi cuerpo (Ajustes → Mi cuerpo)

### Modelo
`UserProfile` (1 por usuario): `Sex` (H/M, para las fórmulas), `BirthDate`, `HeightCm`, `ActivityLevel` (1-5), `Goal` (ganar músculo / mantener / perder grasa).
`BodyMeasurement` (historial): `Date`, `WeightKg`, `WaistCm?`, `NeckCm?`, `HipCm?`, `BodyFatPct?` (si viene de báscula), `Notes?`. Índice único (`UserId`, `Date`).

### Cálculos (`Services/BodyMetrics.cs`, con pruebas)
| Dato | Fórmula | Necesita |
| --- | --- | --- |
| IMC | peso ÷ altura² | peso, altura |
| % de grasa (método de la Marina de EE. UU.) | Hombres: 495 ÷ (1,0324 − 0,19077·log10(cintura − cuello) + 0,15456·log10(altura)) − 450 · Mujeres: añade cadera | cintura, cuello, altura (cm) |
| Masa magra | peso × (1 − %grasa) | % de grasa |
| FFMI (índice de masa magra) normalizado | magra ÷ altura² + 6,1 × (1,8 − altura) | masa magra, altura (m) |
| Gasto en reposo (Mifflin-St Jeor) | 10·peso + 6,25·altura − 5·edad + 5 (H) / −161 (M) | peso, altura, edad, sexo |
| Calorías de mantenimiento | reposo × (1,2 · 1,375 · 1,55 · 1,725 · 1,9 según actividad) | lo anterior |
| Fuerza relativa | 1RM estimado ÷ peso corporal | E |

Si se usa `BodyFatPct` de báscula, tiene prioridad sobre la Marina y la pantalla dice de dónde sale cada número. Todo con un texto de una línea explicando qué es (Carlos no quiere siglas sin explicar).

### Pantalla
Tarjeta superior con peso actual, cambio en 30 días, % de grasa e IMC; botón "Apuntar medidas" (abre un diálogo con hoy por defecto); gráfica de peso con media móvil de 7 días; lista del historial editable.

---

## C. Rutinas: objetivos, rutina del día y archivar

### Modelo
- `RoutineExercise`: `TargetSets` (int?), `TargetRepsMin`, `TargetRepsMax` (int?), `TargetRir` (int?), `RestSeconds` (int?), `Notes` (string?), `SupersetGroup` (int?; mismo número = superserie).
- `Routine`: `IsArchived` (bool), `DayOfWeek` (int?; 1 = lunes), `Description` (string?), `Color` (string?).

### Comportamiento
- **Archivar** en vez de borrar cuando la rutina tiene entrenos (el borrado actual ya lo impide: mantenerlo). La lista oculta las archivadas con un filtro "Ver archivadas" y opción de recuperar.
- **Entreno de hoy:** en la pestaña Entreno, botón grande "Empezar: Torso fuerza" según `DayOfWeek`. Precarga los ejercicios con sus series vacías y el objetivo escrito ("4 × 4-6 · RIR 2 · 3 min").
- **Peso sugerido** (doble progresión, como en `40-Vida/Salud/Entrenamiento.md`): si la última vez completaste todas las series en el máximo del rango → sugiere +2,5 kg (torso) o +5 kg (pierna, según grupo muscular) y el mínimo del rango; si no → mismo peso, intenta una repetición más. Se muestra como texto gris dentro del campo.

Las 5 rutinas del plan se rellenan con sus objetivos desde la tabla de `Entrenamiento.md` (el chat lo hará con el navegador o, cuando exista, con el servidor MCP).

---

## D. Entreno con inicio y fin

### Modelo (`WorkoutSession`)
`StartedAt` (DateTime?), `FinishedAt` (DateTime?), `Status` (enum `InProgress` / `Finished`), `SessionRpe` (int? 1-10: "¿cómo de duro fue?"), `Notes` (string?), `BodyWeightKg` (decimal?; copia del peso del día, para que el historial no cambie si editas mediciones).
`DurationMinutes` pasa a calcularse al terminar (se puede corregir a mano). Migración de datos: los entrenos antiguos quedan `Finished`.

De paso, **eliminar `WorkoutSession.RoutineId` obsoleto** con su migración de datos (el comentario del modelo ya lo pide), comprobando antes que todo está en `SessionRoutines`.

### Flujo
1. "Empezar" crea la sesión con `StartedAt = ahora`, `Status = InProgress`. Solo puede haber una en curso; si existe, la pestaña Entreno abre esa.
2. **Barra fija "Entreno en curso · 47:12"** sobre la barra de pestañas en toda la app (vuelve al entreno con un toque).
3. **Temporizador de descanso:** al marcar una serie hecha arranca la cuenta atrás de `RestSeconds` con vibración al final (Capacitor Haptics + notificación local si la app está en segundo plano).
4. **Botón "Terminar entreno"** (abajo, siempre visible): pregunta "¿Cómo de duro fue?" (1-10) y notas opcionales → `FinishedAt`, duración, `Status = Finished`.
5. **Pantalla de resumen** (también accesible desde el calendario):
   - duración, series hechas frente a objetivo, volumen efectivo y repeticiones totales;
   - **récords nuevos** con medalla: mejor 1RM estimado, más peso, más repeticiones con ese peso, más repeticiones en peso corporal;
   - comparación con la última vez que hiciste esa rutina (flechas ↑ ↓ por ejercicio);
   - músculos trabajados (series por músculo de esta sesión).
6. **Marca sola el hábito "Gimnasio"** de ese día si existe un hábito con ese nombre (configurable en Ajustes: "Hábito que se marca al terminar un entreno").
7. Si una sesión lleva más de 4 h en curso, al abrir la app pregunta "¿Terminaste el entreno de ayer?" con la hora de la última serie como fin.

### Endpoints
`POST /api/workoutsessions/start` (body: `routineIds`) · `POST /api/workoutsessions/{id}/finish` (body: `sessionRpe`, `notes`, `finishedAt?`) → devuelve el resumen · `GET /api/workoutsessions/active` · `GET /api/workoutsessions/{id}/summary`.

---

## E. Estadísticas (pantalla "Progreso" rehecha con 4 pestañas)

Cálculos en el servidor (`Services/GymStatsService.cs`), no en Angular, para que luego los use también el servidor MCP y el Panel.

| Pestaña | Qué muestra |
| --- | --- |
| **Resumen** | Entrenos por semana frente al objetivo (5) · semanas seguidas cumpliendo · duración media · volumen efectivo semanal (barras 12 semanas) · mapa de calor del año tipo GitHub · récords del último mes |
| **Ejercicio** | Selector con buscador · gráfica de **1RM estimado** (fórmula de Epley: carga × (1 + reps ÷ 30), solo series de ≤ 12 reps) y de mejor serie · en `RepsOnly` y peso corporal sin peso: repeticiones totales y máximas · tabla de récords (1, 3, 5, 8, 10 reps) · historial de sesiones · peso sugerido para la próxima |
| **Músculos** | **Series por músculo y semana** (principal = 1, secundario = 0,5) con banda objetivo 10-20 · alerta si un músculo baja de 10 o pasa de 20 · reparto empuje/tirón/pierna |
| **Cuerpo** | Peso, % de grasa, FFMI · **fuerza relativa** (1RM ÷ peso corporal) de press banca, sentadilla, peso muerto rumano, press militar y dominadas, con niveles orientativos |

Diseño: misma línea visual actual (Angular Material + ng2-charts), pensado primero para el móvil; números grandes arriba y gráficas debajo; cada número con su explicación de una línea al tocarlo.

Endpoints: `GET /api/gym/stats/overview?weeks=12` · `GET /api/gym/stats/exercise/{id}` · `GET /api/gym/stats/muscles?weeks=8` · `GET /api/gym/stats/body`.

---

## Calidad
- **Pruebas** (crear proyecto `TaskBoard.Api.Tests` con xUnit): `LoadCalculator` (los 4 modos, unilateral, sin peso corporal, asistencia negativa), Epley, Marina, FFMI, Mifflin, doble progresión, `finish` (una sola sesión activa, permisos por usuario).
- Todas las consultas filtran por `UserId` (como ya se hace). Validar rangos (peso 30-300 kg, factor 0-1,2, RPE 1-10).
- Migraciones con nombre claro (`BodyProfileAndMeasurements`, `ExerciseLoadMode`, `RoutineTargetsAndArchive`, `SessionLifecycle`, `DropLegacySessionRoutineId`) y revisadas antes de aplicar. **Copia de seguridad de la base de datos de Coolify antes de desplegar.**
- No leer ni mostrar `.env`.
- Al terminar: actualizar `README`, generar el APK y escribir un ADR corto en `docs/adr/` (decisión: "carga efectiva calculada en el servidor").

---

## Mensaje para pegar en Claude Code
Abrir en PowerShell dentro de `C:\Users\carlos\TaskBoard` y ejecutar `claude`. Pegar:

```
Lee docs/fase-1-gimnasio.md entero: es la especificación de la fase 1 de TaskBoard escrita por el orquestador.
Trabaja en una rama nueva feat/gym-fase-1. Sigue el "Orden de trabajo" bloque a bloque (B, A, C, D, E y Calidad).
En cada bloque: modelo, migración EF Core (revísala y enséñame el SQL antes de aplicarla en local), DTO, controlador,
servicio y pantalla de Angular, y pruebas. Haz un commit por bloque con mensaje en el estilo del repo (feat(gym): ...).
Antes de empezar cada bloque, dime en 3 líneas qué vas a tocar. Si algo de la especificación choca con el código actual,
para y pregúntame. No leas .env. Al terminar cada bloque comprueba que compilan la API y la web y que pasan las pruebas.
Cuando acabes, escribe un resumen en docs/fase-1-gimnasio-resultado.md con lo hecho, lo pendiente y cómo probarlo.
```

Cuando Claude Code termine, Carlos vuelve al chat del proyecto con el resumen: el chat revisa, despliega con él, archiva las rutinas antiguas desde el navegador y rellena los objetivos de las 5 rutinas.

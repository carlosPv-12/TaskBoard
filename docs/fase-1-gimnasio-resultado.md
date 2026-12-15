# Fase 1 · gimnasio de verdad: resultado

Rama `feat/gym-fase-1`. Un commit por bloque, en el orden B, A, C, D, E y Calidad.

## Hecho

| Bloque | Qué incluye | Migración |
| --- | --- | --- |
| B · Mi cuerpo | Perfil y mediciones (peso, cintura, cuello, etc.), IMC, grasa (báscula o método marina), masa magra, FFMI, calorías. Ajustes → Mi cuerpo con gráfica | `BodyProfileAndMeasurements` |
| A · Tipo de carga | `LoadMode` por ejercicio (barra, por mancuerna, peso corporal con lastre, solo repeticiones), unilateral, músculos secundarios, clasificador automático con vista previa. Carga efectiva y volumen calculados en el servidor ([ADR 0001](adr/0001-carga-efectiva-calculada-en-el-servidor.md)) | `ExerciseLoadMode` |
| C · Rutinas y pestaña Entreno | Objetivos por ejercicio, día, color, archivar, peso sugerido (doble progresión), pestaña «Entreno» | `RoutineTargetsAndArchive` |
| D · Entreno con inicio y fin | Empezar/terminar, un solo entreno en curso, barra «Entreno en curso», descanso con vibración y notificación, dureza 1–10, resumen con récords y comparación, hábito «Gimnasio» marcado solo, aviso de entreno olvidado (>4 h). El calendario sigue registrando días pasados como terminados | `SessionLifecycle`, `DropLegacySessionRoutineId` |
| E · Progreso | Estadísticas en la API (`/api/gym/stats/*`) y 4 pestañas: Resumen, Ejercicio, Músculos, Cuerpo | — |
| Calidad | 64 tests xUnit, README, ADR, versión Android 1.1 (código 2) y APK de depuración | — |

Verificación: `dotnet test` = 64 correctos; `ng build` correcto; `gradlew assembleDebug` correcto.

## Pendiente

- **Aplicar las migraciones en la base local y probar las pantallas en el navegador.** Docker Desktop no estaba arrancado durante todo el trabajo, así que ninguna migración se ha aplicado todavía y las pantallas no se han visto en un navegador. Lo que sí está verificado: compilación, tests (SQLite) y el SQL de las migraciones revisado.
- Prueba con datos pedida: un ejercicio de cada tipo de carga, una medición de peso, una dominada con 10 kg de lastre y otra sin lastre; comprobar volumen y etiquetas (guía abajo).
- **Copia de seguridad de la base de Coolify antes de desplegar** (tarea tuya). `DropLegacySessionRoutineId` borra una columna; antes copia a `WorkoutSessionRoutines` cualquier rutina que faltase.
- El APK está firmado solo con la clave de depuración. Para publicar hace falta el firmado de release.
- Aviso previo: NU1902/NU1903 por `System.Security.Cryptography.Pkcs 9.0.11` (vulnerabilidad conocida, ya estaba antes de esta fase).
- El presupuesto inicial del bundle (500 kB) ya se superaba antes (552 kB); ahora son 575 kB. Las gráficas van en carga diferida.
- Las categorías de músculo son gruesas («Piernas» agrupa cuádriceps, etc.), así que las series por músculo también.
- Los niveles de fuerza relativa son orientativos y están escritos en el servidor; revísalos si quieres otros umbrales.

## Cómo probarlo

1. `docker compose -f docker-compose.local.yml up -d`, y `dotnet run --project TaskBoard.Api` (aplica las migraciones). Web: `cd TaskBoard.Web && npm start`.
2. **Ajustes → Mi cuerpo**: apunta una medición de peso (p. ej. 80 kg).
3. **Rutinas → Clasificar cómo se cargan**: revisa la vista previa. Crea ejercicios de prueba: press banca (barra), curl con mancuernas (por mancuerna), dominadas (peso corporal) y plancha/abdominales (solo repeticiones).
4. **Entreno → Empezar**: apunta dominadas con 10 kg de lastre y otras sin lastre. Esperado con 80 kg y factor 1: la etiqueta dice «Lastre (kg)», con lastre «Peso corporal (80 kg) + 10 kg de lastre» = 90 kg, sin lastre 80 kg; volumen = carga × repeticiones. Curl de 12 kg: «12 kg × 2 = 24 kg».
5. Prueba el descanso (debe vibrar al llegar a 0) y **Terminar entreno** → resumen.
6. **Progreso**: revisa las cuatro pestañas; **Ajustes → Entreno** para el hábito.

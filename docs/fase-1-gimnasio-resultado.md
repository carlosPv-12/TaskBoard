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

## Bloque F · móvil y cronómetros (2026-12-15)

Commits: `fix(web): pantallas sin desplazamiento horizontal…`, `feat(gym): descanso manual…`, `feat(gym): cronómetro en las series de tiempo…`. APK de depuración 1.2 (código 3).

### F1 · Pantallas que se movían hacia los lados

Auditoría con Playwright + Edge en modo móvil (táctil, `isMobile`), 360, 390 y 412 px, **25 pantallas y diálogos por ancho = 75 comprobaciones**. Antes de arreglar, 5 pantallas desbordaban a 360 px (hasta 754 px de ancho). Causas y arreglo, una por una:

| Dónde | Causa | Arreglo |
| --- | --- | --- |
| Entreno con ejercicios de tiempo (min / seg / km / kg) | Material fuerza `width/min-width: 180px` dentro de cada campo; dos campos más el botón sumaban 438 px | Global: `.mat-mdc-form-field-infix { width: auto; min-width: 0 }` y `max-width: 100%` en los campos |
| Calendario (754 px) y Rutinas (521 px) | `grid-template-columns: 1fr` en móvil: `1fr` = `minmax(auto, 1fr)` y se ensancha con su contenido | `minmax(0, 1fr)` en los 8 sitios; `repeat(auto-fit, minmax(Npx, 1fr))` → `minmax(min(Npx, 100%), 1fr)` |
| Descripción de rutina larga sin espacios | Texto que no se parte | `overflow-wrap: anywhere` en títulos, párrafos, listas y celdas |
| Todas | Sin red de seguridad global | **No** se añadió `overflow-x: hidden`: la prueba automática vigila el problema sin taparlo |

Zoom y tamaño de campos:
- `meta viewport`: `width=device-width, initial-scale=1, viewport-fit=cover` + `interactive-widget=resizes-content` (el teclado encoge la página en vez de taparla).
- Letra de los campos: la prueba falla si hay un `input/select/textarea` por debajo de 16 px. Los campos de objetivo del constructor de rutinas tenían 15 px: ahora 16 px (y 40 px de alto).
- `html { text-size-adjust: 100% }`: Android «agranda» el texto de bloques anchos cuando la página es más ancha que la pantalla, que es con mucha probabilidad lo que hacía «crecer» los campos al tocarlos junto al desborde.
- Teclado de Android: `windowSoftInputMode="adjustResize"` en el manifiesto y `Keyboard.resizeOnFullScreen: true` en `capacitor.config.ts` (con Android 15 / edge-to-edge el teclado no redimensiona la WebView por defecto). Las zonas seguras (`safe-area-inset-bottom`) ya estaban en la barra inferior y en las barras fijas.

**Prueba automática:** `npm run test:mobile` (`TaskBoard.Web/tests/mobile-overflow.mjs`). Inicia sesión con un usuario de prueba, deja un entreno en curso, recorre tareas, hábitos, gimnasio (todas las pestañas, entreno en curso y terminado, resumen), ajustes y los diálogos (medición, terminar entreno, editar ejercicio, editar rutina, clasificar) y falla si `scrollWidth > clientWidth` o hay campos con letra < 16 px; al fallar lista qué elementos se salen. Resultado final: **75 comprobaciones, 0 con desplazamiento horizontal**. Con `SHOTS_DIR` guarda capturas a 360 px.

Limitación: lo he probado en un navegador de escritorio emulando móvil, no en un Android real. Si el problema de «el campo crece al escribir» persiste en el APK, hace falta ver el móvil: lo siguiente sería revisar el tamaño de letra del sistema (el WebView respeta la «escala de fuente» de Android).

### F2 · Descanso manual

- Botón de cronómetro en la barra «Entreno en curso» (visible en toda la app) y encima del botón «Terminar entreno» dentro del entreno.
- Duraciones rápidas 1 min, 1:30, 2 min y 3 min; mientras corre, **−15 / +15** y una X para parar. El descanso automático tras cada serie sigue igual.
- La cuenta usa la **hora de fin**, no un contador: se guarda en el dispositivo (sobrevive a recargas y a que Android descargue la app), se recalcula al volver a la app y, en el móvil, reprograma el aviso local al ajustar. Probado: arranca desde el calendario, +15, sigue tras recargar la página, −15, parar.

### F3 · Cronómetro en las series de tiempo

- En la tarjeta de un ejercicio de tiempo: **Empezar** → el tiempo en grande → **Parar y guardar** (guarda `DurationSeconds`). La edición manual sigue debajo («o apunta el tiempo a mano»).
- **Cuenta atrás** opcional con el objetivo de la rutina: nuevo campo `TargetSeconds` en `RoutineExercise` y `SessionExercise` (migración `RoutineTargetSeconds`, dos columnas `int NULL`), editable en el constructor de rutinas («Tiempo (s)» en lugar de repeticiones/RIR para ejercicios de tiempo) y mostrado como «Objetivo: 3 × 45 s · 30 s». Vibración a los **3 s** (el número se pone rojo y pulsa) y al terminar; al llegar a 0 la serie se guarda sola con el tiempo objetivo.
- **Unilaterales** (plancha lateral): al acabar el primer lado aparece «Lado 1 guardado → Ahora el otro lado» (guarda una serie por lado) o «Terminar aquí».
- **Segundo plano / pantalla apagada:** se guarda la hora de inicio (`startedAt`) y el tiempo es `ahora − inicio`; el intervalo solo refresca la pantalla. En cuenta atrás, un aviso local salta al llegar a 0 aunque la app esté en segundo plano (**solo comprobable en el móvil real**). Si al volver la cuenta ya acabó, se guarda sola.
- Solo hay un cronómetro en marcha a la vez (los demás ejercicios lo indican); el descanso se para al empezar una serie.
- Probado en el navegador a 360 px: cuenta atrás de 6 s con aviso a los 3 s y guardado automático (6 s); plancha lateral con «otro lado»; cinta sin objetivo (cuenta hacia arriba) que **sigue tras recargar la página** y se guarda con el tiempo medido. Test de API añadido (65 en total).

### Capturas (360 px, `docs/capturas/fase-1/movil-*-360.png`)

Todas las pantallas y diálogos de la prueba (`movil-<pantalla>-360.png`), más `movil-descanso-*` (selector, barra y entreno) y `movil-cronometro-*` (reposo, cuenta atrás, aviso de 3 s, otro lado, hacia arriba).

### Importante para probar el APK

- El APK se compila con `npm run build:android` (configuración `mobile`) y **apunta a `https://taskboard.capeva26.com/api`, es decir, a producción**. Producción todavía no tiene los endpoints de esta fase (`/workoutsessions/start`, `/gym/stats/…`, `/body/…`) ni las migraciones. Para probar en el móvil hay que desplegar antes (con copia de la base de datos) o apuntar el APK a una API local accesible desde el móvil.
- El README indicaba `npm run build` para el APK: era incorrecto (llama a `/api` relativo y la app no conectaría); corregido. **El APK 1.1 de la entrega anterior se hizo así y no sirve.**
- Esta sesión aplicó en la base local, al arrancar la API para las pruebas, las migraciones `SplitLegMuscleGroups` (sin efecto: no hay ejercicios en «Piernas») y `RoutineTargetSeconds`.

## Prueba en el navegador (2026-12-15)

Base local con las migraciones B, A, C y D aplicadas (`dotnet ef database update`, sin errores), API y web en local, usuario de prueba `fase1@test.local`, Edge automatizado con Playwright en 390 px (móvil) y 1280 px (escritorio). Capturas en `docs/capturas/fase-1/` (`*-390.png` y `*-1280.png`). Consola del navegador sin errores.

| Comprobación | Resultado |
| --- | --- |
| Un ejercicio de cada tipo de carga | OK. Press banca (barra): «Peso». Curl (por mancuerna): «Kg por mancuerna», aviso «12 kg × 2 = 24 kg», volumen 240. Dominadas (peso corporal): «Lastre (kg)». Abdominales (solo repeticiones): sin campo de peso, cuenta repeticiones |
| Medición de 80 kg | OK. «Peso corporal (80 kg) + 10 kg de lastre» |
| Dominada con 10 kg de lastre | 90 kg × 8 = **720** OK |
| Dominada sin lastre | 80 kg × 8 = **640** OK; cabecera de la tarjeta 1.360 kg |
| Volumen total del entreno | 720 + 640 + 480 + 240 = **2.080 kg** OK |
| Empezar entreno, barra «Entreno en curso» | OK (también visible desde el calendario) |
| Temporizador de descanso | Aparece tras apuntar una serie (0:08 con el descanso del objetivo), cuenta atrás y desaparece al llegar a 0. La vibración y la notificación solo se pueden comprobar en el móvil real: **sin probar** |
| Terminar y resumen | OK: dureza 8/10, notas, series 5/12, volumen, músculos, comparación con la sesión anterior |
| Hábito «Gimnasio» | Marcado el día del entreno (fila en `HabitLogs`) |
| Las 4 pestañas de Progreso | OK (Resumen, Ejercicio, Músculos, Cuerpo) |

### Fallos encontrados y corregidos

1. La pestaña Entreno daba «No se pudo cargar» con `ng serve` en el puerto 4200: la API local solo permite el origen `http://localhost:4300` (CORS). No es un fallo de la app; se usó 4300.
2. Entreno en curso mostraba el campo «Duración (min)» manual: sobra, la mide el cronómetro. Ahora solo sale en entrenos terminados.
3. La fecha del resumen salía «15 De Diciembre» (CSS `capitalize`). Corregido.
4. Pestaña Músculos: con entrenos solo de esta semana salía 0 en todo (juzga la última semana completa). Ahora enseña también «esta semana».

### Sin probar o con limitaciones

- Vibración y notificación del descanso: solo en el móvil real (APK).
- La captura de Progreso → Cuerpo es anterior al cambio de niveles de fuerza (punto 7); el resto de capturas son actuales.
- La API aplica sola las migraciones al arrancar, así que **no la he vuelto a arrancar** después de crear `SplitLegMuscleGroups`.

## Pendiente

- **Migración `SplitLegMuscleGroups` (Piernas → Cuádriceps / Isquios / Glúteos / Gemelos): creada y commiteada, NO aplicada.** Espera tu visto bueno a la lista de reglas (abajo). Aplicarla = arrancar la API o `dotnet ef database update`.
  - Solo toca ejercicios que hoy están en «Piernas», por nombre sin tildes ni mayúsculas, la primera regla que encaja gana: `hip thrust` → Glúteos; `gemelo` → Gemelos; `femoral` o `rumano` → Isquios; `sentadilla`, `prensa` o `extension` → Cuádriceps.
  - Lo que no encaje se queda en «Piernas» (el código lo sigue contando como pierna). Ya no se ofrece en el selector de la app.
  - Se mantiene «Glúteos» (plural), que ya existía en la app, en vez de «Glúteo».
  - En la base local no hay ningún ejercicio en «Piernas» (solo Press Banca, Dominadas, Aperturas, Curll, Cinta y plancha), así que aquí no cambia nada.
- **Copia de Coolify**: no se ha tocado producción. El despliegue lo hacéis juntos después; antes, copia de la base de datos (`DropLegacySessionRoutineId` borra una columna).
- **Firmado de release del APK**: preparado en `android/app/build.gradle` (lee `android/keystore.properties`, ignorado por git, o variables de entorno `TASKBOARD_KEYSTORE`, `TASKBOARD_KEYSTORE_PASSWORD`, `TASKBOARD_KEY_ALIAS`, `TASKBOARD_KEY_PASSWORD`). Falta crear la clave (comando abajo) y el archivo con las contraseñas. El APK de release no se ha generado.
- Los umbrales de fuerza relativa son una simplificación de las tablas de Strength Level (una sola fila de peso: 80 kg hombres, 60 kg mujeres). La fuente está en el comentario de `GymStatsService.cs`.

### Crear la clave de release

```
keytool -genkeypair -v -keystore C:\Users\carlos\keystores\taskboard-release.jks -alias taskboard -keyalg RSA -keysize 2048 -validity 10000
```

Después copia `TaskBoard.Web/android/keystore.properties.example` a `keystore.properties`, rellena las contraseñas y ejecuta `cd TaskBoard.Web/android && ./gradlew assembleRelease`. Guarda una copia de la clave fuera del equipo: si se pierde, no se podrá actualizar la app publicada.

## Resuelto después de la primera entrega

- NU1902/NU1903: `System.Security.Cryptography.Pkcs` y `Microsoft.Bcl.Cryptography` (dependencias transitivas de `Microsoft.Data.SqlClient`) fijadas a 10.0.16; `dotnet list package --vulnerable` ya no da resultados.
- Bundle: Gimnasio, Progreso, Mi cuerpo y Chart.js se cargan solo al entrar (rutas perezosas; Chart.js en un chunk aparte de 220 kB). El inicial es 574,6 kB, así que el aviso pasa de 500 a 600 kB en `angular.json`: el límite ya se superaba antes de esta fase (552 kB, Material + Angular + el shell) y el aumento son el servicio del entreno en curso y sus diálogos.

## Cómo probarlo

1. `docker compose -f docker-compose.local.yml up -d`, y `dotnet run --project TaskBoard.Api` (aplica las migraciones). Web: `cd TaskBoard.Web && npm start`.
2. **Ajustes → Mi cuerpo**: apunta una medición de peso (p. ej. 80 kg).
3. **Rutinas → Clasificar cómo se cargan**: revisa la vista previa. Crea ejercicios de prueba: press banca (barra), curl con mancuernas (por mancuerna), dominadas (peso corporal) y plancha/abdominales (solo repeticiones).
4. **Entreno → Empezar**: apunta dominadas con 10 kg de lastre y otras sin lastre. Esperado con 80 kg y factor 1: la etiqueta dice «Lastre (kg)», con lastre «Peso corporal (80 kg) + 10 kg de lastre» = 90 kg, sin lastre 80 kg; volumen = carga × repeticiones. Curl de 12 kg: «12 kg × 2 = 24 kg».
5. Prueba el descanso (debe vibrar al llegar a 0) y **Terminar entreno** → resumen.
6. **Progreso**: revisa las cuatro pestañas; **Ajustes → Entreno** para el hábito.

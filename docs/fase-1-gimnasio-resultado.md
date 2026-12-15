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

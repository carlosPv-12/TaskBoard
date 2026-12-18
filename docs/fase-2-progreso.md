# Fase 2 · registro de progreso (hito 2.1)

## Reglas acordadas
- Migraciones que solo añaden (o rellenan datos sin borrar): se aplican sin esperar y el SQL queda en `fase-2-resultado.md`. Si borran o cambian datos o columnas, se pregunta antes.
- Se pregunta también ante decisiones de producto que la especificación no resuelva. Lo técnico se decide y se apunta aquí.

## 2026-12-17 13:41 · Bloque A: tokens y servidor MCP base
**Hecho**
- Tokens personales (`tb_pat_`), registro de uso, Ajustes → Conexiones y `/mcp` con 7 herramientas de gimnasio, cuerpo y hábitos.
- Migración `ApiTokens` aplicada en local (SQL aprobado).
- `dotnet test` 82/82, `test:mobile` 81 comprobaciones sin desplazamiento, prueba con MCP Inspector.

**Decisiones**
- Los tokens solo valen en `/mcp`, no en la API REST. Cambiar o restablecer la contraseña los revoca.
- Máximo 10 tokens activos; límite de 60 lecturas y 20 escrituras por minuto y token, y 150 peticiones por minuto e IP en `/mcp`.
- `ModelContextProtocol.AspNetCore` 2.4.1. La imagen de la API (Ubuntu 24.04) ya trae `tzdata`.
- `test:mobile` cierra los entrenos de prueba de hace más de 12 h: su aviso tapaba los diálogos.
- Aviso al móvil: hook `Notification` en `~/.claude/settings.json` (fuera del repositorio), probado.

**Pregunta pendiente:** ninguna.

## 2026-12-17 13:51 · Bloque B: Ejercicios en su pestaña
**Hecho**
- Pestaña Gimnasio → Ejercicios con carga, músculos, rutinas y última marca; al tocar se abre el progreso.
- Rutinas queda solo para rutinas, con «＋ Crear ejercicio nuevo» dentro del editor.
- `GET /api/exercises/overview` y herramienta `gym_ejercicios_listar`. Sin migración.
- `dotnet test` 83/83 y `test:mobile` 87 comprobaciones.

**Decisiones**
- La «última marca» es la mejor serie (más peso) del último entreno terminado.
- El mismo diálogo sirve para crear y editar un ejercicio.
- En el móvil, las secciones con más de 3 pestañas ponen el icono encima del nombre (con 5 no cabían).
- La prueba móvil falla ahora si hay pestañas ocultas y exige que el diálogo se abra de verdad.

**Pregunta pendiente:** ninguna.

## 2026-12-17 13:51 · Bloque C: pregunta antes de empezar
**Hecho:** nada todavía (bloques A y B terminados y en commit).
**Pregunta pendiente:** (1) qué entra en el filtro «Hoy» de Tareas; (2) dónde se ven las tareas completadas con los filtros nuevos.

## 2026-12-17 14:03 · Bloque C: tareas sencillas y largas
**Hecho**
- Áreas (8 de serie), tipos de tarea, pasos, %, horas y fechas. Migración `LongTasks` aplicada en local (solo añade y rellena `Status`; SQL en `fase-2-resultado.md`).
- Pantalla Tareas con filtros por chips, tarjetas con barra, lista compacta, alta por tipo y detalle.
- MCP `tareas_listar`, `tareas_guardar`, `tareas_progreso`, `areas_listar`, `areas_objetivos`.
- `dotnet test` 88/88 y `test:mobile` 93 comprobaciones.

**Decisiones**
- «Hoy» = vence hoy o atrasada, o con el cronómetro en marcha; los bloques del horario se suman en el bloque D. (Elegido por ti.)
- Las completadas van en una sección plegada al final. (Elegido por ti.)
- Las subtareas heredan el área y van siempre dentro de su tarea; borrar la principal borra los pasos y su tiempo.
- El % se redondea hacia abajo y el modo por defecto es: horas si hay objetivo; subtareas en cursos y proyectos; manual en el resto.
- `tareas_progreso` con porcentaje pasa la tarea a modo manual; `tareas_guardar` solo cambia lo que recibe y nunca borra pasos.
- Las áreas se crean la primera vez que se piden, no en la migración.

**Pregunta pendiente:** ninguna.

## 2026-12-17 14:09 · Bloque D: horario del día
**Hecho**
- `DayPlan` y `DayBlock` con la migración `DayPlans` (solo tablas nuevas, aplicada en local; SQL en `fase-2-resultado.md`).
- Pestaña y pantalla inicial «Hoy»: nota, línea de tiempo, bloque actual, resumen por área, crear a mano.
- MCP `dia_obtener`, `dia_planificar`, `dia_bloque_actualizar`, `dia_bloque_completar`.
- Gimnasio y hábitos preguntan antes de marcar su bloque (y el bloque, antes de marcar el hábito).
- Todo el «hoy» de la API y la web usa la hora de Madrid (aprobado).
- `dotnet test` 93/93 y `test:mobile` 102 comprobaciones.

**Decisiones**
- Los bloques de un día no pueden solaparse; como mucho 30.
- Mientras no haya tiempos (bloque E), «empezado» = algún bloque que ya no está pendiente: entonces `dia_planificar` exige `reemplazar=true`.
- Al borrar una tarea, rutina o hábito, el bloque se conserva sin el enlace.

**Pregunta pendiente:** ninguna.

## 2026-12-17 14:14 · Bloque E: tiempo (pendiente de la migración)
**Hecho**
- Servicio único de tiempo, `/api/time`, herramientas `tiempo_*`, minutos reales en los bloques, ▶/⏹, corrección manual, «¿Has terminado?» y avisos del horario.
- `dotnet test` 97/97 y la web compila. Sin aplicar la migración ni pasar `test:mobile`, sin commit.

**Decisiones**
- El endpoint antiguo de cronómetro (APK 1.2) usa el mismo servicio: empezar uno para el otro.
- `tiempo_resumen` pide `tasks:read` (es de solo lectura); el resto, `time:write`.
- Cerrar «¿Has terminado?» sin responder equivale a «15 min más».
- Ajustes → Notificaciones tiene un interruptor nuevo para los avisos del horario (activado).

**Pregunta pendiente:** visto bueno a la migración `TimeTracking` (SQL en `fase-2-resultado.md`).

## 2026-12-17 14:21 · Bloque E: tiempo, terminado
**Hecho**
- Aplicadas en local `TimeTracking` (con tu visto bueno) y `KeepTimeOnTaskDelete` (solo restricciones).
- Comprobados tus dos puntos, con una prueba por caso: rehacer el día, borrar bloque, borrar área y borrar tarea conservan el tiempo.
- `dotnet test` 101/101, `test:mobile` 105, y recorrido en navegador de ▶ y «¿Has terminado?».

**Decisiones**
- Al borrar una tarea, su cronómetro en marcha se para y los avisos de la app dicen que las horas se conservan.

**Pregunta pendiente:** ninguna.

## 2026-12-17 14:25 · Cierre del hito 2.1
**Hecho**
- Guía de prueba, despliegue y SQL en `fase-2-resultado.md`; README, modelo de amenazas y ADR 0003; capturas a 360 px; APK de depuración 1.3.
- Recorrido con MCP Inspector en local, correcto.

**Pendiente de ti:** revisar y desplegar. No empiezo el 2.2 hasta que me lo digas. Nada subido a remoto.

## 2026-12-17 17:00 · Bloque F: Inicio con widgets
**Hecho**
- Rama `feat/fase-2-inicio-cerebro` desde `main`. Tabla `UserDashboards` (solo añade, aplicada en local), `/api/home/*` y la pantalla Inicio con edición, arrastre y catálogo.
- «Hoy» sale de la barra; `/day/:fecha` se abre desde su widget. La app arranca en Inicio.

**Decisiones**
- «Fondo oscuro y acento naranja»: la app sigue el tema del sistema como hasta ahora; Inicio usa el acento naranja. No fuerzo el modo oscuro.
- «Ejercicios que han mejorado»: mejor 1RM estimado de los últimos 30 días frente a lo anterior.
- Plan 2027: cuentan las horas desde el 17-12-2026 en todas las áreas menos Personal; los hitos son todas las tareas de tipo Meta.
- Vaciar Inicio se respeta; los tipos de widget desconocidos se ignoran.
- «Semana de descarga» y el widget Cerebro dependen de las notas: van en el bloque G.

## 2026-12-17 17:01 · Bloque F: pendiente de la prueba móvil completa
- Claude Code paró la API local y la prueba móvil porque el PC se quedó casi sin memoria. A 360 px pasaron 32 comprobaciones, incluidas las tres de Inicio; faltan las últimas 6 de 360 y todas las de 390 y 412. Sin commit.
- **Pendiente de ti:** liberar memoria y avisarme. Para el bloque G, guardar el token de GitHub en user-secrets (`Brain:GitHubToken`).

## 2026-12-17 19:28 · Bloque F: terminado
**Tus respuestas:** Inicio usa el acento y el tema comunes (quitado el naranja); hitos = tareas Meta, aprobado; prueba móvil de un ancho en un ancho y sin servidores encendidos al acabar.

**Hecho**
- `test:mobile` a 360, 390 y 412 por separado: 38 comprobaciones cada uno, sin fallos. `dotnet test` 106/106.
- Recorrido en navegador del modo edición: tamaño, arrastre, quitar, añadir y que persista.
- Corregido: los botones del catálogo se leían todos como «Añadir».

**Pregunta pendiente:** ninguna.

## 2026-12-17 19:43 · Bloque G: cerebro
**Hecho**
- Caché de notas desde GitHub, capturas, `/api/brain/*`, herramientas `cerebro_*`, pestaña Cerebro, «+ Idea» con cola sin conexión y widget Cerebro. Migración `BrainNotes` (solo tablas nuevas).
- `dotnet test` 121/121; `test:mobile` 43 comprobaciones por ancho (360, 390, 412) sin fallos, contra un GitHub simulado (`tests/fake-github.mjs`).
- Con tu token, solo lectura: sincroniza y lee preguntas, bitácora e hitos. No he escrito nada en tu repositorio.

**Decisiones**
- El cerebro solo lo ve la cuenta de `Brain:OwnerEmail`; sin ella queda desconectado (la app admite registros).
- En las notas no se cargan imágenes ni HTML activo.
- La API REST del cerebro admite tokens con permiso `brain:*` (como decía el plan) y registra su uso.
- En la tabla de hitos, las filas sin año heredan el de la anterior; las que solo dicen el mes no se muestran.
- El paquete inicial de la web pasa 13 kB del aviso de 600 kB.
- «Compartir con TaskBoard» en Android: pendiente (la especificación permite dejarlo).

**Pregunta pendiente:** qué es la «semana de descarga» del widget Plan 2027 (cómo se sabe que toca). De momento no se muestra.

## 2026-12-17 19:49 · Bloque H: calidad (fin del hito 2.2)
**Hecho**
- Prueba nueva: cada herramienta MCP exige su permiso (tabla fija de las 26) y una cuenta ajena no lee el cerebro.
- ADR 0002, modelo de amenazas, README, `fase-2-resultado.md` (guía y despliegue), capturas a 360 px con datos inventados y APK 1.4.
- `dotnet test` 123/123; `test:mobile` 43 comprobaciones por ancho (360, 390, 412) sin fallos.
- Arreglado al revisar las capturas: la búsqueda partía la palabra resaltada.

**Parado antes de desplegar.** Sin subir ni fusionar la rama.

**Pregunta pendiente:** la «semana de descarga» del widget Plan 2027 (ver bloque G).

## 2026-12-17 20:10 · Hito 2.2 aprobado
- Visto bueno de Carlos. Se fusiona en `main`.
- **Siguiente mejora (aprobada, sin programar):** «semana de descarga» en el widget Plan 2027. Las fechas están en el cerebro, en `10-Plan-2027/Semanas-de-descarga.md`, en el frontmatter (lista `descargas`, cada una con inicio y fin). Resuelve la pregunta pendiente de los bloques G y H.

## 2026-12-17 21:45 · fix/sesion-y-actualizaciones · 1, sesión (diagnóstico, sin arreglar)
- No son renovaciones en paralelo: con varias peticiones rechazadas a la vez sale una sola (ya estaba resuelto).
- Reproducido: (a) una segunda pestaña renueva con el refresh token viejo que guarda en memoria; (b) la respuesta de una renovación se pierde y la app reintenta con el viejo. En ambos, pasados 30 s, el servidor lo toma por robo y cierra la sesión en todos los dispositivos.
- Correcto: la casilla guarda en `localStorage`; ni los tokens personales ni el límite de peticiones afectan a la renovación.

**Pregunta pendiente:** si el servidor debe perdonar la respuesta perdida (reutilizar un token cuyo sustituto nunca se ha usado).

## 2026-12-17 22:04 · fix/sesion-y-actualizaciones · 1, sesión (arreglada)
**Decisión de Carlos:** A y B, ligando la sesión a un `deviceId` y perdonando solo mismo dispositivo, sustituto sin usar y menos de 7 días.

**Hecho:** servidor y web según [ADR 0004](adr/0004-renovacion-de-sesion.md), Ajustes → Conexiones → Sesiones, migración `SessionDevices` (solo añade). `dotnet test` 134/134; `test:mobile` 43 por ancho sin fallos; `tests/session-refresh.mjs` en el navegador, todo correcto.

**Decisiones técnicas**
- El `deviceId` va en la cabecera `X-Device-Id`.
- Un token vigente desde otra instalación se rechaza sin gastarlo.
- Arreglado de paso: tras cambiar la contraseña, un dispositivo antiguo cerraba también la sesión nueva.
- El margen de 30 s ya no cubre a otro dispositivo ni a un sustituto anulado.

## 2026-12-17 22:06 · fix/sesion-y-actualizaciones · 2, APK de release
- Versión 1.5 (`versionCode 6`). `assembleRelease` falla si falta la clave; el comando para crearla está en `android/keystore.properties.example`.
- Probado con una clave desechable fuera del repositorio (firmado y verificado); clave y APK borrados.
- El APK instalado hasta ahora es de depuración, firmado con otra clave: para pasar al release hay que desinstalarlo una vez.

## 2026-12-17 22:11 · fix/sesion-y-actualizaciones · 3, aviso de versión
- `GET /api/app/version` público; la versión se anuncia con `App__Release__VersionCode` y `App__Release__VersionName`.
- En Android, aviso con «Descargar» y «Ahora no», al abrir y al volver a la app. Probado en el navegador simulando el puente nativo.
- `/descargas/` en nginx desde una carpeta persistente: el APK no entra en git ni en la imagen.
- `dotnet test` 138/138; `test:mobile` 43 por ancho sin fallos; README con los pasos para publicar.

**Parado antes de desplegar.** Sin subir ni fusionar.

## 2026-12-17 23:40 · fix/sesion-y-actualizaciones · publicar el APK con un comando
**Petición de Carlos:** sin `scp`; `POST /api/app/releases`, script y descarga desde la API.

**Hecho:** endpoint, descarga, scope `app:publish`, `scripts/publicar-apk.ps1`; fuera la carpeta `/descargas/` de nginx y las variables `App__Release__*`. Volumen: `/app/releases` en taskboard-api. `dotnet test` 144/144; `test:mobile` 43 por ancho; script probado de punta a punta contra la API local firmando con la clave de Carlos (sin leer `keystore.properties`).

**Decisiones técnicas**
- «Mi cuenta» es `App:OwnerEmail` o `Brain:OwnerEmail`.
- El cuerpo de la petición es el APK (PowerShell 5.1 no sube formularios con facilidad).
- La publicación vive en `release.json` junto al APK: sin migración.
- Se rechazan APK sin firma, de depuración o de otro paquete.

**Parado antes de desplegar.** Sin subir ni fusionar.

## 2026-12-17 · fix/sesion-y-actualizaciones · certificado fijado y fusión en main
**Petición de Carlos:** fijar la huella del certificado, `app:publish` solo en tokens de 30 días, fusionar en `main` y push.

**Hecho:** `App__SigningCertSha256`, lectura de los bloques v2/v3, [ADR 0005](adr/0005-publicacion-del-apk.md). `dotnet test` 150/150; probado con el APK de release real y con una copia firmada con otra clave.

**Decisiones técnicas**
- Se exige la huella en todos los firmantes de todos los bloques: comprobar uno solo se podría esquivar.
- Sin huella configurada no se publica nada.

## 2026-12-17 23:58 · Fallos encontrados por Carlos (pendientes)
- **Ajustes → Entreno:** el desplegable "Hábito que se marca al terminar un entreno" se abre estrechísimo (unos 50 px): las opciones salen cortadas letra a letra («A (e lla «», «N», «Le»…). Hacer que el panel del select tenga al menos el ancho del campo y que el campo ocupe el ancho de la tarjeta. Añadirlo a test:mobile.
- **Cerebro:** el contador "Capturas sin procesar" cuenta `00-Bandeja/Capturas/README.md` como captura (sale 1 con la bandeja vacía). Ignorar README.md y la subcarpeta `procesadas/`; contar solo archivos con `estado: pendiente` en el frontmatter.
- **Ajustes:** debajo de "Cerrar sesión", junto a "TaskBoard", mostrar la versión instalada (versionName y versionCode en el APK; en la web, la del build) y, si hay una más nueva, "Actualizar a la X".
- **Confirmado en el APK 1.5 (18 dic):** el desplegable de Ajustes → Entreno sigue saliendo estrecho.

## 2026-12-18 · fix/fase-2-3 · 1, sesión que no se mantiene en el APK 1.5 (diagnóstico)
**Cómo se investigó:** emulador Android (API 36) con el APK de depuración apuntando a una API local, controlando el WebView por DevTools (sin móvil conectado, no se pudo mirar el de Carlos). Producción: `/api/app/version` da 1.5, el preflight CORS desde `https://localhost` admite `X-Device-Id` y `/api/Auth/refresh` responde 401 con cuerpo `{"error":"Sesión no válida…"}` a un token falso; el servidor es el nuevo.

**Lo que está bien:** el `deviceId` persiste (Preferences, `taskboard_device`); el refresh token está en `localStorage` y sobrevive a cerrar la app; matar la app con el access token caducado y reabrirla renueva sin pedir login.

**Causa encontrada (la única reproducida):** el `localStorage` del WebView **no es duradero**. Con `am force-stop` justo después de escribir, faltaron claves en `localStorage` (`j1`, `j2`) y `Preferences` las conservó todas. El refresh token rota en cada renovación: si Android mata la app poco después de renovar (algo habitual al abrirla, mirar y cerrarla), queda guardado el token ya gastado. El servidor perdona un token perdido (ADR 0004), pero no si ya se había usado su sustituto ni pasados 7 días, y entonces cierra todas las sesiones del dispositivo.

**Lo que no pude comprobar:** que sea *esta* la causa en el móvil de Carlos (no pude verlo ni ver su registro de seguridad). Por eso, además del arreglo, la pantalla de acceso dice ahora por qué se cerró la sesión («el servidor no reconoció la sesión» / «no había sesión guardada»), y Ajustes → Conexiones → Sesiones guarda los eventos de seguridad del servidor (reutilización, otro dispositivo).

**Arreglo:** en la app, la sesión vive en `Preferences` (almacén en memoria que escribe en orden a SharedPreferences) con migración desde el `localStorage` de la 1.5, sin cerrar la sesión a nadie. Comprobado en el emulador: tras instalar encima, las claves pasaron a Preferences y la app siguió dentro; reabrir tras `force-stop` mantiene la sesión.

## 2026-12-18 · fix/fase-2-3 · 2, arreglos apuntados
- **Desplegable de Ajustes → Entreno:** el campo ocupa la tarjeta y el panel nunca baja de 240 px ni del ancho del campo. `test:mobile` lo mide a 360/390/412 (tarjeta, campo, panel y opciones cortadas).
- **Versión en Ajustes:** «TaskBoard 1.5 (6)» en la app, «TaskBoard 1.6 · web» en el navegador (`environment.version`, súbela con cada release) y, si hay APK más nuevo, «Actualizar a la X» (también tras «Ahora no»).
- **Capturas sin procesar:** solo cuentan los archivos directos de la bandeja con `estado: pendiente`; el README y `procesadas/` no. Con tests.
- **Semana de descarga:** el widget Plan 2027 lee `10-Plan-2027/Semanas-de-descarga.md` (lista `descargas` del encabezado) y avisa durante la semana y 14 días antes. Solo para la cuenta que ve el cerebro. Con tests y comprobado contra el archivo real.
- **Racha del gimnasio:** no cuadraba porque usaba un objetivo fijo de 5 entrenos y contaba entrenos (dos en un día, dos). Ahora usa el hábito del gimnasio (el elegido en Ajustes o «Gimnasio»): su objetivo semanal, sus días marcados y su unidad (semanas, o días si es diario), con `HabitProgress`, la misma cuenta que la pantalla de hábitos. Sin hábito, queda como antes pero contando días distintos.

## 2026-12-18 · fix/fase-2-3 · 3, gimnasio sin conexión
**Hecho:** empezar, apuntar series y terminar sin cobertura; copia local durable; envío automático (al volver la conexión, al abrir la app y cada 30 s) con `PUT /api/WorkoutSessions/offline/{clientId}` idempotente (migración `WorkoutClientId`, solo añade; SQL en `fase-2-resultado.md`). Aviso discreto de «sin conexión».

**Decisiones técnicas**
- El entreno entero viaja en un solo envío y el servidor deja exactamente esas series: reenviar da el mismo resultado. Un entreno empezado con conexión que se corta se «adopta» con su id real.
- Una sola copia pendiente a la vez; sin conexión no hay sugerencias de progresión ni resumen (llega tras el envío).
- Las rutinas y el catálogo se guardan al abrirlos con conexión y se borran al cerrar sesión; el entreno sin enviar no, y solo se envía a su cuenta.
- Un error del servidor (no de red) no se reintenta solo: sale un aviso con «Reintentar».
- Pruebas: 6 de servidor nuevas (`OfflineSessionTests`) y `tests/offline-gym.mjs` en el navegador con la red cortada.
- No probado: el flujo completo sin conexión dentro del APK (sí la migración de sesión y que el plugin de voz abre el reconocedor del sistema).

## 2026-12-18 · fix/fase-2-3 · 4, «+ Idea» por voz
Botón de micrófono en la hoja «+ Idea». Android: `DictationPlugin` (reconocimiento del sistema, sin permiso de micrófono para la app; comprobado en el emulador que abre el reconocedor). Navegador: `SpeechRecognition` si existe. En español; si no hay ninguno, no aparece. Probado en el navegador con una API de voz simulada. **No probado dictando de verdad** (el emulador no oye).

## 2026-12-18 · fix/fase-2-3 · 5, despliegue automático
Workflow `.github/workflows/desplegar.yml` y pasos en el README («Despliegue automático»). No se ha tocado Coolify ni se han creado secretos; sin ellos el workflow solo ejecuta pruebas. Los nombres de los campos de la API de Coolify salen de mi conocimiento de la v4, **sin verificar contra tu instancia**.

## 2026-12-18 · fix/fase-2-3 · cierre
`dotnet test` 168/168 (antes 150); `test:mobile` 47 comprobaciones por ancho (360/390/412) sin fallos; `offline-gym.mjs` correcto. APK **1.6 (versionCode 7)** de release, firmado con tu certificado (SHA-256 `35a06fd3…c764af`), compilado, **sin publicar**. **Parado antes de desplegar.**

## 2026-12-18 · Fase 2.3 fusionada en main
- Fusionada sin fast-forward. El despliegue automático queda **solo con pruebas**: los secretos `COOLIFY_*` no se crean.
- **Pendiente de plataforma:** el panel de Coolify necesita un dominio con HTTPS para que GitHub pueda llamar a su API. Cuando lo tenga, seguir el README («Despliegue automático»).
- APK 1.6 compilado y **sin publicar**.

## 2026-12-18 13:45 · Ideas de Carlos tras usarla en el gimnasio (para la próxima ronda)
- **Terminar ejercicio:** dentro de un entreno, cada ejercicio queda siempre abierto. Añadir un botón "Terminar ejercicio" (y ofrecerlo solo al llegar a las series objetivo) que lo marque como completado: tarjeta plegada con ✓ y resumen (3 × 8 · 90 kg), el siguiente ejercicio se abre solo y arriba un progreso "Ejercicio 3 de 8 · quedan 5" con barra. Se puede reabrir un ejercicio terminado. Que funcione sin conexión y que el resumen final distinga hechos, a medias y saltados.
- **Revisar la parte de Cerebro** en uso real (pendiente de concretar con Carlos tras unos días).

## 2026-12-18 · feat/terminar-ejercicio · «Terminar ejercicio» (APK 1.7)
**Hecho** (idea de Carlos tras entrenar):
- **Modelo:** `SessionExercise.Status` (Pending, Done, Skipped) y `CompletedAt`. Migración `SessionExerciseState`: solo añade las columnas y deja «hechos» los ejercicios que ya tenían series (SQL en `fase-2-resultado.md`). «A medias» no es un estado guardado: es Pending con series.
- **API:** `PUT /api/WorkoutSessions/{id}/exercises/{ejercicio}/status` (idempotente; 409 si el entreno ya está terminado). El resumen trae `exercises` con hechos, a medias, saltados y sin empezar (y los nombres de a medias y saltados). El envío sin conexión lleva `status` y `completedAt` por ejercicio.
- **Pantalla del entreno:** «Terminar ejercicio» y «Saltar ejercicio» en cada tarjeta; al terminar o saltar se pliega (✓ y «2 × 8 · 60 kg», o «Saltado»), el siguiente pendiente se abre solo y se lleva a la vista; tocar una tarjeta plegada ofrece «Reabrir». Los demás pendientes se ven plegados («toca para abrir»). Al llegar a las series objetivo sale «¿Terminar ejercicio?» y el botón se resalta; nunca se termina solo.
- **Progreso:** «Ejercicio 3 de 8 · quedan 5» con barra arriba del entreno y en la barra fija «Entreno en curso».
- **Terminar entreno** con ejercicios sin cerrar: «Te quedan 2 ejercicios» (a medias y sin empezar) y «Terminar igualmente». El resumen final distingue hechos, a medias y saltados.
- **Sin conexión:** el estado va en la copia del móvil y en el envío idempotente; comprobado que llega y no duplica.
- **Conector MCP:** `gym_entrenos` devuelve `estado` por ejercicio: hecho, a medias, saltado o pendiente.

**Decisiones técnicas**
- «Terminar ejercicio» exige al menos una serie (un ejercicio sin series se salta, no se termina). Reabrir no toca las series.
- Fuera de un entreno en curso las tarjetas no se pliegan (un entreno terminado se ve entero).
- Al terminar el entreno no se cambia el estado de nadie: un ejercicio con series que no se terminó queda «a medias», no «hecho».
- Los entrenos con ejercicios sin cerrar siguen pudiendo terminarse; solo se pregunta.
- Si el entreno se empezó con conexión y se cortó, el estado de los ejercicios también se guarda en el móvil y llega con el resto al enviarse.

**Pruebas:** `dotnet test` 175/175 (7 nuevas en `ExerciseStatusTests`: estados, reabrir, idempotencia, 409/404, resumen, conector, migración de datos ejecutando su SQL en SQLite y sincronización sin conexión). `test:mobile` 360/390/412 sin fallos (con un entreno de ejercicios hecho, saltado y a medias). `tests/terminar-ejercicio.mjs` (nuevo, 27 comprobaciones en el navegador, incluido sin conexión) y `offline-gym.mjs` correctos. Captura: `docs/capturas/entreno-tres-estados.png`. APK **1.7 (versionCode 8)** compilado, **sin publicar**. Parado antes de desplegar.
- **(18 dic, en el gimnasio) Descanso que falta:** hay ejercicios sin descanso (los que no vienen de una rutina con objetivo o los añadidos a mano al entreno), y entonces no salta el temporizador. Usar un descanso por defecto cuando no hay objetivo: 120 s en básicos (sentadilla, peso muerto, press, remo, dominadas) y 75 s en el resto, configurable en Ajustes → Entreno. Revisar también los ejercicios de las rutinas que hayan quedado sin `RestSeconds`.
- **(18 dic) No se pueden editar los ejercicios:** Carlos no encuentra cómo cambiar el nombre ni nada de un ejercicio. Comprobar en el APK, a 360 px, que en la pestaña Ejercicios al tocar un ejercicio se abre "Editar" (nombre, grupo, tipo de carga, secundarios). Desde un entreno en curso: tocar el nombre del ejercicio → "Editar ejercicio" y "Cambiar por otro" (por si la máquina está ocupada o no existe en su gimnasio).

## 2026-12-18 · main · descanso por defecto y editar / «Cambiar por otro» (dentro de la 1.7)
**Descanso por defecto**
- Ajustes → Entreno: «Ejercicios básicos» (120 s) y «Resto» (75 s), de 15 a 900 s. Migración `RestDefaults` (solo añade dos columnas a `UserProfiles`; null = el valor de fábrica, así que quien no lo toca sigue los cambios futuros; SQL en `fase-2-resultado.md`).
- Tras cada serie: el descanso del objetivo de la rutina si lo tiene (0 = sin descanso, se respeta) y, si no, el de Ajustes según el ejercicio sea básico o no. Básico = el nombre trae sentadilla, peso muerto, press, remo, dominada (y equivalentes en inglés); no cuentan los de aislamiento (press francés, aperturas, curl, extensiones...). Se decide por nombre (`utils/rest-defaults.ts`): no hay campo «básico» en el catálogo.
- Se guarda una copia en el móvil, así que el descanso por defecto funciona sin conexión.
- **Rutinas sin `RestSeconds`:** no se ha tocado ningún dato; esos ejercicios usan ahora el descanso por defecto al entrenar, que es justo lo que faltaba. Si quieres un descanso concreto en uno, se pone en el editor de la rutina.

**Editar ejercicios**
- Pestaña Ejercicios: tocar un ejercicio abre «Editar» (antes abría su progreso y «Editar» estaba escondido en el menú ⋮, por eso no se encontraba). «Ver progreso» pasa al menú. Comprobado a 360/390/412 px.
- En el entreno: tocar el nombre de un ejercicio abierto saca «Editar ejercicio», «Cambiar por otro» y el resto del menú; también están en el ⋮. Editar cambia el ejercicio del catálogo (vale para todos los entrenos) y se refleja al momento.

**Cambiar por otro**
- `PUT /api/WorkoutSessions/{id}/exercises/{ejercicio}/replace`. El nuevo ocupa el hueco: conserva orden, descanso, notas y estado; el objetivo solo si es del mismo tipo (fuerza ↔ tiempo lo borra). La lista del diálogo saca primero los del mismo grupo muscular.
- **Decisión:** solo se puede cambiar un ejercicio **sin series** (con series, 409 y el menú sale desactivado). Cambiarlo debajo dejaría series de un ejercicio atribuidas a otro; si hay series, se quitan antes.
- **Sin conexión:** el cambio queda en la copia del móvil y viaja en el envío (`replacesExerciseId`), así el servidor lo pone en el mismo hueco, sin dejar el antiguo.
- **Cambio de comportamiento del envío sin conexión:** la lista del móvil es ahora la que vale del todo: lo que se quitó o se cambió en el móvil en un entreno que ya estaba en el servidor también desaparece allí (antes un ejercicio quitado sin conexión se quedaba). Solo afecta a entrenos enviados desde la app 1.6/1.7 en curso; los entrenos terminados no se tocan.
- **Límite:** editar un ejercicio (nombre, grupo…) sí necesita conexión; sin ella sale un aviso.

**Pruebas:** `dotnet test` 181/181 (6 nuevas en `ExerciseEditTests`). `test:mobile` 360/390/412: 150 comprobaciones, 0 fallos (3 diálogos nuevos y los campos nuevos de Ajustes → Entreno). `tests/cambiar-ejercicio.mjs` (nuevo, 17 comprobaciones: editar desde Ejercicios y desde el entreno, «Cambiar por otro» con y sin conexión —entreno empezado sin conexión, cambio, series, terminar, envío sin duplicar—, descanso 90/75/120 s y Ajustes). `terminar-ejercicio.mjs` y `offline-gym.mjs` siguen correctos. APK **1.7 (versionCode 8)** recompilado con esto, **sin publicar**.

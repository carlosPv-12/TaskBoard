# TaskBoard

Tareas, hábitos, finanzas y gimnasio en una sola app. API .NET 10 + SQL Server y web Angular 20 (también APK con Capacitor).

## Estructura

| Carpeta | Contenido |
| --- | --- |
| `TaskBoard.Api` | API ASP.NET Core, EF Core, migraciones (se aplican solas al arrancar) |
| `TaskBoard.Api.Tests` | Tests xUnit (SQLite en memoria): `dotnet test TaskBoard.Api.Tests` |
| `TaskBoard.Web` | Angular + Capacitor (`android/`) |
| `docs` | Especificaciones y decisiones (`docs/adr`) |

## Arranque local

1. Base de datos: `docker compose -f docker-compose.local.yml up -d`.
2. Secretos de la API con `dotnet user-secrets` (cadena de conexión y clave JWT); no van en el repositorio.
3. API: `dotnet run --project TaskBoard.Api`. Web: `cd TaskBoard.Web && npm install && npm start`.

> Al arrancar, la API aplica las migraciones pendientes. **Antes de desplegar, haz una copia de la base de datos de producción.**

## Gimnasio (fase 1)

- **Entreno**: pestaña inicial. «Empezar» crea un entreno en curso (solo uno a la vez) con cronómetro, descanso entre series con vibración/aviso y «Terminar entreno» (dureza 1–10 y notas), que abre el resumen con récords y comparación. Los días pasados se registran desde el **Calendario** y quedan terminados.
- **Rutinas**: objetivos por ejercicio (series, repeticiones, RIR, descanso), día de la semana, color y archivado. El peso sugerido usa doble progresión.
- **Cómo se carga cada ejercicio**: barra/máquina, por mancuerna, peso corporal (con lastre) o solo repeticiones. La carga efectiva y el volumen se calculan en el servidor ([ADR 0001](docs/adr/0001-carga-efectiva-calculada-en-el-servidor.md)).
- **Mi cuerpo** (Ajustes): peso, medidas, IMC, grasa (báscula o método marina), masa magra, FFMI y calorías.
- **Progreso**: Resumen, Ejercicio (1RM Epley, récords por repeticiones), Músculos (series por semana, banda 10–20) y Cuerpo (fuerza relativa).
- **Ajustes → Entreno**: qué hábito se marca al terminar un entreno (por defecto el llamado «Gimnasio»).

Especificación completa: [docs/fase-1-gimnasio.md](docs/fase-1-gimnasio.md).

## Centro del día (fase 2)

- **Inicio** (pantalla inicial): widgets que se pueden mover, cambiar de tamaño, quitar y añadir. El widget Hoy abre el horario del día, con cronómetro por bloque y «¿Has terminado?».
- **Tareas**: sencillas o largas (curso, proyecto, meta), con áreas, pasos, horas y %.
- **Conector para Claude** (MCP) en `/mcp`, con tokens personales creados en Ajustes → Conexiones. Para probarlo en local: `npx @modelcontextprotocol/inspector --cli http://localhost:5057/mcp --transport http --header "Authorization: Bearer $TOKEN" --method tools/list`.
- **Cerebro**: las notas de Obsidian (un repositorio privado de GitHub) para leer y buscar, y «+ Idea» para apuntar, también sin conexión.
- Las horas del horario son de Madrid; los instantes se guardan en UTC.

### Configurar el cerebro (`Brain__*`)

| Variable de la API | Qué es |
| --- | --- |
| `Brain__GitHubToken` | Token de GitHub de grano fino: solo el repositorio de notas, *Contents: Read and write*. **Secreto** |
| `Brain__OwnerEmail` | La única cuenta que ve el cerebro |
| `Brain__Repo`, `Brain__Branch`, `Brain__SyncMinutes` | Opcionales (repositorio de notas, `main`, 5) |

En local: `dotnet user-secrets set "Brain:GitHubToken" "<token>" --project TaskBoard.Api` y lo mismo con `Brain:OwnerEmail`. En Docker Compose: `BRAIN_GITHUB_TOKEN` y `BRAIN_OWNER_EMAIL`. Para probar sin tocar el repositorio real, ver `TaskBoard.Web/tests/fake-github.mjs`.

### Conectar Claude

Ajustes → Conexiones → crear token con los permisos que se quieran. En la app de Claude, conector personalizado con la URL `https://taskboard.capeva26.com/mcp` y la cabecera `Authorization: Bearer <token>`.

Decisiones: [ADR 0002](docs/adr/0002-cerebro-via-api-de-github.md) y [ADR 0003](docs/adr/0003-claude-planifica-taskboard-ejecuta.md). Especificación: [docs/fase-2-centro-del-dia.md](docs/fase-2-centro-del-dia.md). Resultado y despliegue: [docs/fase-2-resultado.md](docs/fase-2-resultado.md). Amenazas: [docs/seguridad](docs/seguridad/modelo-amenazas-fase-2.md).

## APK

```
cd TaskBoard.Web
npm run build:android          # build con la configuración «mobile» (URL de la API real) + cap sync
cd android && ./gradlew assembleDebug
```

El APK queda en `android/app/build/outputs/apk/debug/`. **No uses `npm run build` para el APK**: esa configuración llama a `/api` relativo y la app no conectaría con el servidor.

`assembleDebug` sirve para probar. El que se instala y se publica es el **release firmado**.

### Una sola vez

1. **Clave de firma**: créala y apúntala en `TaskBoard.Web/android/keystore.properties` (ignorado por git); el comando está en `keystore.properties.example`. Guarda copia del `.jks` y la contraseña fuera del ordenador.
2. **Volumen**: en Coolify, recurso **taskboard-api** → *Persistent Storage* → *Volume Mount*, con destino `/app/releases`, y redespliega. Sin él, cada despliegue borra el APK publicado. (Si usas una carpeta del servidor en vez de un volumen: `chown 1654` sobre ella.)
3. **Cuenta que publica**: la de `Brain__OwnerEmail`. Para usar otra, `App__OwnerEmail`.
4. **Huella del certificado**: en Coolify, **taskboard-api**, variable `App__SigningCertSha256` (en Docker Compose, `APP_SIGNING_CERT_SHA256`). Sin ella no se puede publicar. Se saca con (pide la contraseña de la clave):
   ```powershell
   & "C:\Program Files\Android\Android Studio\jbr\bin\keytool.exe" -list -v -keystore C:\Users\carlos\keystores\taskboard-release.jks -alias taskboard | Select-String 'SHA256:'
   ```
   El valor es lo que va detrás de `SHA256:` (con o sin los dos puntos). No es un secreto.
5. **Token**: Ajustes → Conexiones → Crear token → permisos «Publicar la app». Guárdalo en tu usuario de Windows, sin que quede en el historial de la terminal, y abre una terminal nueva:
   ```powershell
   [Environment]::SetEnvironmentVariable('TASKBOARD_PUBLISH_TOKEN', (Read-Host 'Pega el token'), 'User')
   ```
   Queda sin cifrar en tu perfil de Windows; si se filtra, revócalo en Conexiones. Dura **30 días como máximo**: cuando caduque, crea otro.
6. **Móvil**: si tienes instalado el APK de depuración, desinstálalo antes (está firmado con otra clave).

### Publicar una versión

1. En `android/app/build.gradle`, sube `versionCode` (**siempre** mayor que el anterior) y `versionName`. Commit.
2. Desde la raíz del repositorio:
   ```powershell
   .\scripts\publicar-apk.ps1
   ```

Compila el release, lo sube a `POST /api/app/releases` y queda anunciado. Funciona desde cualquier red, en el ordenador que tenga la clave y el SDK de Android. La API rechaza lo que no sea un APK de release firmado de `com.capeva26.taskboard` con tu certificado ([ADR 0005](docs/adr/0005-publicacion-del-apk.md)), o con un `versionCode` que no sea mayor.

Descarga: `https://taskboard.capeva26.com/api/app/download/taskboard.apk`. Al abrir la app, los móviles con una versión anterior verán «Hay una versión nueva» con el botón Descargar.

**Deshacer una publicación** (no hay endpoint): por SSH, borra `release.json` del volumen; entonces se puede volver a publicar. Los móviles que ya instalaron esa versión necesitan una con `versionCode` mayor.

## Sesión

La sesión se renueva sola y queda ligada a cada instalación ([ADR 0004](docs/adr/0004-renovacion-de-sesion.md)). Los dispositivos abiertos y el registro de seguridad están en Ajustes → Conexiones → Sesiones.

## Pruebas

- API: `dotnet test TaskBoard.Api.Tests`.
- Móvil (sin desplazamiento horizontal a 360/390/412 px): con la API en `:5057` y la web en `:4300` (`ng serve --port 4300`), `cd TaskBoard.Web && npm run test:mobile`. Variables: `BASE_URL`, `API_URL`, `TEST_EMAIL`, `TEST_PASSWORD`, `BROWSER_PATH`, `SHOTS_DIR` (guarda capturas a 360 px) y `WIDTHS` (p. ej. `WIDTHS=360`, para ir ancho a ancho). Las pantallas del cerebro necesitan la API apuntando al GitHub simulado.
- Sesión en el navegador (dos pestañas, respuesta perdida): `node tests/session-refresh.mjs`, con los mismos servidores.

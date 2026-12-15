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

## APK

```
cd TaskBoard.Web
npm run build:android          # build con la configuración «mobile» (URL de la API real) + cap sync
cd android && ./gradlew assembleDebug
```

El APK queda en `android/app/build/outputs/apk/debug/`. **No uses `npm run build` para el APK**: esa configuración llama a `/api` relativo y la app no conectaría con el servidor.

Firmado de release: copia `android/keystore.properties.example` a `keystore.properties` (ignorado por git), rellénalo y usa `./gradlew assembleRelease`.

## Pruebas

- API: `dotnet test TaskBoard.Api.Tests`.
- Móvil (sin desplazamiento horizontal a 360/390/412 px): con la API en `:5057` y la web en `:4300` (`ng serve --port 4300`), `cd TaskBoard.Web && npm run test:mobile`. Variables: `BASE_URL`, `API_URL`, `TEST_EMAIL`, `TEST_PASSWORD`, `BROWSER_PATH`, `SHOTS_DIR` (guarda capturas a 360 px).

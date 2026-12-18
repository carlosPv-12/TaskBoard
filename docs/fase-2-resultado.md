# Fase 2 · resultado del hito 2.2

Rama `feat/fase-2-inicio-cerebro`. Bloques F, G y H terminados. **Nada desplegado ni subido.**
El hito 2.1 ya está en producción.

## Qué hay de nuevo
- **Inicio**: la pantalla inicial, con widgets (Hoy, Cronómetro, Gimnasio, Hábitos, Tareas largas, Plan 2027, Cuerpo, Cerebro y Preguntar a Claude). Pulsación larga o «Editar» para moverlos, cambiar el tamaño, quitarlos o añadir.
- **Navegación**: Inicio · Tareas · Hábitos · Gimnasio · Cerebro. «Hoy» se abre desde su widget.
- **Cerebro**: Hoy (situación, preguntas, bitácora, hitos), Buscar, lectura de notas y Mis capturas.
- **«+ Idea»**: botón en toda la app; sin conexión, la captura espera en el móvil y se envía sola.
- **Conector**: 5 herramientas `cerebro_*` (26 en total).

Capturas a 360 px en [capturas/fase-2](capturas/fase-2) (con datos y notas inventados). Seguridad: [modelo de amenazas](seguridad/modelo-amenazas-fase-2.md). Decisiones: [ADR 0002](adr/0002-cerebro-via-api-de-github.md) y [registro](fase-2-progreso.md).

## Comprobado
- `dotnet test`: 123 pruebas.
- `test:mobile`: 43 comprobaciones por ancho (360, 390 y 412 px) sin desplazamiento horizontal.
- En el navegador, contra un GitHub simulado: una nota con `<script>`, imagen remota y enlace `javascript:` no ejecuta ni carga nada; enlaces entre notas; guardar una idea; sin conexión queda en cola y se envía al volver; editar Inicio.
- Con tu repositorio real, **solo lectura**: sincroniza y lee preguntas, bitácora e hitos.

## Sin comprobar
- **Escribir una captura en tu repositorio real** (y que llegue a Obsidian). Es el primer paso de la guía.
- El APK 1.4 en un móvil, incluida la cola sin conexión y «Abrir en Obsidian».
- Las herramientas `cerebro_*` desde la app de Claude.
- Las migraciones sobre una copia de los datos de producción.

## Límites conocidos
- «Semana de descarga» no aparece en el widget Plan 2027: la especificación no dice cómo saber cuándo toca.
- En los hitos del cerebro, las filas que solo dicen el mes («Marzo») no se muestran.
- «Compartir con TaskBoard» desde otras apps de Android: pendiente.
- Las notas del cerebro no se guardan en el móvil: sin conexión solo funciona «+ Idea».
- La web pasa 13 kB del aviso de tamaño inicial (600 kB).
- Sin notificaciones push (igual que en 2.1).

## Guía de prueba (15 minutos)
1. Toca **+ Idea**, escribe «prueba 2.2» y guarda. En GitHub debe aparecer un archivo en `00-Bandeja/Capturas/` (y en Obsidian al sincronizar). Bórralo después si quieres.
2. Modo avión → otra idea → «Se enviará cuando haya conexión». Quita el modo avión y mira **Cerebro → Mis capturas**.
3. **Cerebro → Hoy**: compara preguntas e hitos con tus notas. **Buscar** una palabra con tilde sin ponerla.
4. **Inicio**: mantén pulsado un widget, muévelo, cambia su tamaño, quita uno y añádelo otra vez. Cierra y abre la app.
5. En el widget **Hoy**, abre el día.
6. Claude: crea un token nuevo con `brain:read` y `brain:write` (más los que ya usabas), ponlo en el conector y prueba «¿cómo voy con el plan?», «busca en mis notas …» y «apunta esta idea: …».

## Despliegue
1. **Copia de la base de datos** y comprueba que el archivo existe. En el terminal del contenedor de SQL Server:
   ```sh
   /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -b -Q "BACKUP DATABASE [TaskBoard] TO DISK = N'/var/opt/mssql/data/TaskBoard-antes-fase2-2.bak' WITH CHECKSUM, INIT; RESTORE VERIFYONLY FROM DISK = N'/var/opt/mssql/data/TaskBoard-antes-fase2-2.bak' WITH CHECKSUM"
   ```
   Ajusta el nombre de la base de datos si en producción es otro.
2. En Coolify, en **taskboard-api**, añade `Brain__GitHubToken` (marcado como secreto) y `Brain__OwnerEmail` (el correo de tu cuenta de TaskBoard en producción).
3. Fusiona la rama en la que despliega Coolify.
4. Despliega **primero la API** (aplica las migraciones al arrancar; mira el log) y **después la web**.
5. Abre Cerebro: debe decir «Sincronizado hace…». Si dice «Cerebro sin conectar», revisa el correo y el token.
6. Instala el APK 1.4.

**Vuelta atrás:** despliega la versión anterior. Las migraciones de 2.2 solo añaden tablas, así que la 2.1 funciona con ellas; la copia es por si acaso.

## Antes: hito 2.1
Conector MCP y tokens, horario del día, tareas largas, pestaña de ejercicios y tiempo por tarea, bloque y área. Desplegado y en producción; su guía está en el historial de este archivo y sus decisiones en [ADR 0003](adr/0003-claude-planifica-taskboard-ejecuta.md).

## Después del 2.2: sesión, APK 1.5 y publicación

Fusionado en `main` («Sesión, APK firmado y actualizaciones»). **Sin desplegar.**

- La sesión ya no se pierde con dos pestañas ni con una respuesta perdida ([ADR 0004](adr/0004-renovacion-de-sesion.md)). Sesiones y registro en Ajustes → Conexiones.
- APK de release firmado, versión 1.5 (`versionCode 6`), y aviso «Hay una versión nueva».
- Publicación con un comando: `scripts/publicar-apk.ps1` → `POST /api/app/releases` (tu cuenta, con sesión o token `app:publish`). El APK se guarda y se descarga desde la API, que solo admite tu certificado de firma ([ADR 0005](adr/0005-publicacion-del-apk.md)).

### Despliegue
1. Copia de la base de datos (como arriba, con otro nombre de archivo).
2. En Coolify, **taskboard-api** → *Persistent Storage* → **Volume Mount** con destino **`/app/releases`**. Añade la variable **`App__SigningCertSha256`** (README, «Una sola vez», dice cómo sacarla).
3. Despliega **primero la API** (migración `SessionDevices`, solo añade) y después la web.
4. **Recarga o cierra las pestañas abiertas** de TaskBoard: una con el código antiguo puede pedirte entrar otra vez.
5. Crea el token «Publicar la app» (30 días), guárdalo en `TASKBOARD_PUBLISH_TOKEN` y ejecuta `.\scripts\publicar-apk.ps1` (README, «Publicar una versión»).
6. En el móvil, desinstala el APK de depuración, instala el que se descarga de `https://taskboard.capeva26.com/api/app/download/taskboard.apk` y entra. Desde la 1.6, avisará solo.

Las sesiones antiguas salen como «Sesión anterior» hasta que caducan o se renuevan.

### Comprobado
- `dotnet test`: 150 pruebas. `test:mobile`: 43 por ancho sin desplazamiento horizontal.
- El script contra la API local, firmando con tu clave: compila, publica, la descarga es idéntica al archivo, una segunda publicación se niega y el APK de depuración se rechaza.
- Con la huella fijada: tu APK de release entra y una copia firmada con una clave desechable se rechaza.
- La imagen de la API (sin root) escribe en un volumen nuevo montado en `/app/releases`.

### Sin comprobar
- La subida y la descarga en producción (a través del proxy de Coolify) y el volumen allí.
- El release instalado en un móvil y el aviso en un Android real (probado simulando el puente nativo).
- La sesión en producción durante varios días.

## SQL de las migraciones
La API las aplica sola al arrancar. **Haz una copia de la base de datos antes de desplegar.**

### ApiTokens (bloque A): solo tablas nuevas

```sql
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE TABLE [ApiTokens] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [Name] nvarchar(60) NOT NULL,
        [Prefix] nvarchar(12) NOT NULL,
        [TokenHash] varbinary(32) NOT NULL,
        [Scopes] nvarchar(300) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [LastUsedAt] datetime2 NULL,
        [LastUsedIp] nvarchar(45) NULL,
        [RevokedAt] datetime2 NULL,
        CONSTRAINT [PK_ApiTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ApiTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE TABLE [ApiAuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [ApiTokenId] int NOT NULL,
        [At] datetime2 NOT NULL,
        [Tool] nvarchar(80) NOT NULL,
        [Success] bit NOT NULL,
        [DurationMs] int NOT NULL,
        CONSTRAINT [PK_ApiAuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ApiAuditLogs_ApiTokens_ApiTokenId] FOREIGN KEY ([ApiTokenId]) REFERENCES [ApiTokens] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE INDEX [IX_ApiAuditLogs_ApiTokenId_At] ON [ApiAuditLogs] ([ApiTokenId], [At]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE INDEX [IX_ApiAuditLogs_At] ON [ApiAuditLogs] ([At]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ApiTokens_TokenHash] ON [ApiTokens] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    CREATE INDEX [IX_ApiTokens_UserId] ON [ApiTokens] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217121726_ApiTokens'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217121726_ApiTokens', N'10.0.12');
END;

COMMIT;
GO


```

### LongTasks (bloque C): tabla y columnas nuevas, y rellena `Status` en las tareas hechas

```sql
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [AreaId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [Description] nvarchar(2000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [DueDate] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [ExternalKey] nvarchar(80) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [Kind] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [ParentId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [ProgressMode] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [ProgressPercent] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [SortOrder] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [Source] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [StartDate] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [Status] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [TargetMinutes] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD [Url] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    CREATE TABLE [Areas] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [Name] nvarchar(60) NOT NULL,
        [Color] nvarchar(20) NOT NULL,
        [Icon] nvarchar(40) NOT NULL,
        [WeeklyGoalMinutes] int NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_Areas] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Areas_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    CREATE INDEX [IX_Tasks_AreaId] ON [Tasks] ([AreaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    CREATE INDEX [IX_Tasks_ParentId] ON [Tasks] ([ParentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Tasks_UserId_ExternalKey] ON [Tasks] ([UserId], [ExternalKey]) WHERE [ExternalKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Areas_UserId_Name] ON [Areas] ([UserId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD CONSTRAINT [FK_Tasks_Areas_AreaId] FOREIGN KEY ([AreaId]) REFERENCES [Areas] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    ALTER TABLE [Tasks] ADD CONSTRAINT [FK_Tasks_Tasks_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [Tasks] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    EXEC(N'UPDATE [Tasks] SET [Status] = 3 WHERE [IsDone] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217125650_LongTasks'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217125650_LongTasks', N'10.0.12');
END;

COMMIT;
GO


```

### DayPlans (bloque D): solo tablas nuevas

```sql
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217130454_DayPlans'
)
BEGIN
    CREATE TABLE [DayPlans] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [Date] date NOT NULL,
        [Note] nvarchar(4000) NULL,
        [CreatedBy] int NOT NULL,
        CONSTRAINT [PK_DayPlans] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DayPlans_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217130454_DayPlans'
)
BEGIN
    CREATE TABLE [DayBlocks] (
        [Id] int NOT NULL IDENTITY,
        [DayPlanId] int NOT NULL,
        [Start] time NOT NULL,
        [End] time NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Kind] int NOT NULL,
        [AreaId] int NULL,
        [TaskItemId] int NULL,
        [RoutineId] int NULL,
        [HabitId] int NULL,
        [PlannedMinutes] int NOT NULL,
        [Status] int NOT NULL,
        [Details] nvarchar(4000) NULL,
        CONSTRAINT [PK_DayBlocks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DayBlocks_Areas_AreaId] FOREIGN KEY ([AreaId]) REFERENCES [Areas] ([Id]),
        CONSTRAINT [FK_DayBlocks_DayPlans_DayPlanId] FOREIGN KEY ([DayPlanId]) REFERENCES [DayPlans] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_DayBlocks_Habits_HabitId] FOREIGN KEY ([HabitId]) REFERENCES [Habits] ([Id]),
        CONSTRAINT [FK_DayBlocks_Routines_RoutineId] FOREIGN KEY ([RoutineId]) REFERENCES [Routines] ([Id]),
        CONSTRAINT [FK_DayBlocks_Tasks_TaskItemId] FOREIGN KEY ([TaskItemId]) REFERENCES [Tasks] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217130454_DayPlans'
)
BEGIN
    CREATE INDEX [IX_DayBlocks_AreaId] ON [DayBlocks] ([AreaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217130454_DayPlans'
)
BEGIN
    CREATE INDEX [IX_DayBlocks_DayPlanId] ON [DayBlocks] ([DayPlanId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217130454_DayPlans'
)
BEGIN
    CREATE INDEX [IX_DayBlocks_HabitId] ON [DayBlocks] ([HabitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217130454_DayPlans'
)
BEGIN
    CREATE INDEX [IX_DayBlocks_RoutineId] ON [DayBlocks] ([RoutineId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217130454_DayPlans'
)
BEGIN
    CREATE INDEX [IX_DayBlocks_TaskItemId] ON [DayBlocks] ([TaskItemId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217130454_DayPlans'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DayPlans_UserId_Date] ON [DayPlans] ([UserId], [Date]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217130454_DayPlans'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217130454_DayPlans', N'10.0.12');
END;

COMMIT;
GO


```

### TimeTracking (bloque E): CAMBIA una columna (`TaskItemId` pasa a opcional) y rellena `UserId`

```sql
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TimeEntries]') AND [c].[name] = N'TaskItemId');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [TimeEntries] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [TimeEntries] ALTER COLUMN [TaskItemId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    ALTER TABLE [TimeEntries] ADD [AreaId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    ALTER TABLE [TimeEntries] ADD [DayBlockId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    ALTER TABLE [TimeEntries] ADD [Note] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    ALTER TABLE [TimeEntries] ADD [Source] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    ALTER TABLE [TimeEntries] ADD [UserId] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    EXEC(N'UPDATE e SET e.[UserId] = t.[UserId] FROM [TimeEntries] e INNER JOIN [Tasks] t ON t.[Id] = e.[TaskItemId]');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    CREATE INDEX [IX_TimeEntries_AreaId] ON [TimeEntries] ([AreaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    CREATE INDEX [IX_TimeEntries_DayBlockId] ON [TimeEntries] ([DayBlockId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    CREATE INDEX [IX_TimeEntries_UserId_StartedAt] ON [TimeEntries] ([UserId], [StartedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    ALTER TABLE [TimeEntries] ADD CONSTRAINT [FK_TimeEntries_Areas_AreaId] FOREIGN KEY ([AreaId]) REFERENCES [Areas] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    ALTER TABLE [TimeEntries] ADD CONSTRAINT [FK_TimeEntries_DayBlocks_DayBlockId] FOREIGN KEY ([DayBlockId]) REFERENCES [DayBlocks] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    ALTER TABLE [TimeEntries] ADD CONSTRAINT [FK_TimeEntries_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131204_TimeTracking'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217131204_TimeTracking', N'10.0.12');
END;

COMMIT;
GO


```

### KeepTimeOnTaskDelete (bloque E): solo restricciones, el tiempo ya no se borra con su tarea

```sql
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131650_KeepTimeOnTaskDelete'
)
BEGIN
    ALTER TABLE [TimeEntries] DROP CONSTRAINT [FK_TimeEntries_Tasks_TaskItemId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131650_KeepTimeOnTaskDelete'
)
BEGIN
    ALTER TABLE [TimeEntries] ADD CONSTRAINT [FK_TimeEntries_Tasks_TaskItemId] FOREIGN KEY ([TaskItemId]) REFERENCES [Tasks] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217131650_KeepTimeOnTaskDelete'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217131650_KeepTimeOnTaskDelete', N'10.0.12');
END;

COMMIT;
GO


```

### UserDashboard (hito 2.2, bloque F): solo una tabla nueva

```sql
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217152727_UserDashboard'
)
BEGIN
    CREATE TABLE [UserDashboards] (
        [UserId] int NOT NULL,
        [LayoutJson] nvarchar(max) NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_UserDashboards] PRIMARY KEY ([UserId]),
        CONSTRAINT [FK_UserDashboards_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217152727_UserDashboard'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217152727_UserDashboard', N'10.0.12');
END;

COMMIT;
GO
```

### BrainNotes (hito 2.2, bloque G): solo tablas nuevas

```sql
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217183153_BrainNotes'
)
BEGIN
    CREATE TABLE [BrainCaptures] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [ClientId] nvarchar(40) NULL,
        [Path] nvarchar(400) NOT NULL,
        [Type] nvarchar(20) NOT NULL,
        [Text] nvarchar(max) NOT NULL,
        [Link] nvarchar(2000) NULL,
        [Source] nvarchar(20) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_BrainCaptures] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_BrainCaptures_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217183153_BrainNotes'
)
BEGIN
    CREATE TABLE [BrainNotes] (
        [Path] nvarchar(400) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [Sha] nvarchar(64) NOT NULL,
        [Title] nvarchar(300) NOT NULL,
        [Folder] nvarchar(400) NOT NULL,
        [Frontmatter] nvarchar(max) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [Links] nvarchar(max) NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [SyncedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_BrainNotes] PRIMARY KEY ([Path])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217183153_BrainNotes'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_BrainCaptures_UserId_ClientId] ON [BrainCaptures] ([UserId], [ClientId]) WHERE [ClientId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217183153_BrainNotes'
)
BEGIN
    CREATE INDEX [IX_BrainCaptures_UserId_CreatedAt] ON [BrainCaptures] ([UserId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217183153_BrainNotes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217183153_BrainNotes', N'10.0.12');
END;

COMMIT;
GO
```

### SessionDevices (fix de sesión): solo columnas y una tabla nuevas

```sql
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217205555_SessionDevices'
)
BEGIN
    ALTER TABLE [RefreshTokens] ADD [ClosedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217205555_SessionDevices'
)
BEGIN
    ALTER TABLE [RefreshTokens] ADD [DeviceId] nvarchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217205555_SessionDevices'
)
BEGIN
    ALTER TABLE [RefreshTokens] ADD [DeviceName] nvarchar(60) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217205555_SessionDevices'
)
BEGIN
    CREATE TABLE [SecurityEvents] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [At] datetime2 NOT NULL,
        [Type] nvarchar(20) NOT NULL,
        [Device] nvarchar(16) NULL,
        [Ip] nvarchar(45) NULL,
        CONSTRAINT [PK_SecurityEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SecurityEvents_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217205555_SessionDevices'
)
BEGIN
    CREATE INDEX [IX_SecurityEvents_UserId_At] ON [SecurityEvents] ([UserId], [At]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217205555_SessionDevices'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217205555_SessionDevices', N'10.0.12');
END;

COMMIT;
GO
```


### WorkoutClientId (fix 2-3, entrenos sin conexión): solo una columna y un índice nuevos

```sql
Build started...
Build succeeded.
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218104045_WorkoutClientId'
)
BEGIN
    ALTER TABLE [WorkoutSessions] ADD [ClientId] nvarchar(40) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218104045_WorkoutClientId'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_WorkoutSessions_UserId_ClientId] ON [WorkoutSessions] ([UserId], [ClientId]) WHERE [ClientId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218104045_WorkoutClientId'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261218104045_WorkoutClientId', N'10.0.12');
END;

COMMIT;
GO
```


### SessionExerciseState (feat/terminar-ejercicio): solo dos columnas nuevas; los ejercicios que ya tenían series quedan «hechos»

No borra ni cambia datos existentes: `Status` nace en 0 (pendiente) y la última sentencia pone 1 (hecho) y la hora de la última serie solo a los ejercicios con series.

```sql
Build started...
Build succeeded.
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218124754_SessionExerciseState'
)
BEGIN
    ALTER TABLE [SessionExercises] ADD [CompletedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218124754_SessionExerciseState'
)
BEGIN
    ALTER TABLE [SessionExercises] ADD [Status] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218124754_SessionExerciseState'
)
BEGIN
    EXEC(N'UPDATE SessionExercises SET Status = 1, CompletedAt = (SELECT MAX(ws.CreatedAt) FROM WorkoutSets ws WHERE ws.SessionExerciseId = SessionExercises.Id) WHERE EXISTS (SELECT 1 FROM WorkoutSets ws WHERE ws.SessionExerciseId = SessionExercises.Id)')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218124754_SessionExerciseState'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261218124754_SessionExerciseState', N'10.0.12');
END;

COMMIT;
GO
```


### RestDefaults (descanso por defecto): solo dos columnas nuevas, sin tocar datos

```sql
Build started...
Build succeeded.
BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218131926_RestDefaults'
)
BEGIN
    ALTER TABLE [UserProfiles] ADD [RestBasicSeconds] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218131926_RestDefaults'
)
BEGIN
    ALTER TABLE [UserProfiles] ADD [RestOtherSeconds] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218131926_RestDefaults'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261218131926_RestDefaults', N'10.0.12');
END;

COMMIT;
GO
```

# Fase 2 · resultado del hito 2.1

La guía de prueba y los pasos de despliegue se completan al cerrar el hito.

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
